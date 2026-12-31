Imports System.Security.Cryptography
Imports System.IO
Imports System.Security


Module MdlTests

    ''' <summary>
    ''' Recursively processes all files in a folder and writes the hash files out to a .INI file
    ''' </summary>
    ''' <param name="StrPath">Source Folder</param>
    ''' <param name="StrDestinationFileName">Destination file name</param>
    Public Function GetHashesOfFilesInFolder(StrPath As String, StrDestinationFileName As String) As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()

                Dim ObjResult As New ClsBatchResult("List hashes")
                Dim DictHashes As New Concurrent.ConcurrentDictionary(Of String, String)

                ' The destination file itself changes each time
                Dim LstFiles As Generic.List(Of String) = MdlBatch.EnumerateDirectoriesRecursive(StrPath, True).
                    SelectMany(Function(d) Directory.GetFiles(d)).
                    Where(Function(f) f.Equals(StrDestinationFileName, StringComparison.OrdinalIgnoreCase) = False).ToList()

                MdlBatch.Run(ObjResult, LstFiles, Function(f) f,
                    Function(StrFileName As String) As String
                        DictHashes(StrFileName) = MdlTests.GenerateHash("sha256", StrFileName)
                        Return Nothing
                    End Function,
                    True, Nothing, Nothing)

                ' Write the whole [Hashes] section in one go, in the order of the files.
                Dim SbOutput As New Text.StringBuilder()
                SbOutput.AppendLine("[Hashes]")
                For Each StrFileName As String In LstFiles
                    If DictHashes.ContainsKey(StrFileName) = True Then
                        SbOutput.AppendLine(StrFileName.Replace(StrPath & "\", "") & "=" & DictHashes(StrFileName))
                    End If
                Next
                File.WriteAllText(StrDestinationFileName, SbOutput.ToString())

                Return ObjResult

            End Function)

    End Function

    ''' <summary>
    ''' Function to obtain the desired hash of a file
    ''' </summary>
    ''' <param name="StrHashType">Hash type</param>
    ''' <param name="StrFileName">Source file name</param>
    ''' <returns></returns>
    Function GenerateHash(ByVal StrHashType As String, ByVal StrFileName As String) As String

        ' Typed as HashAlgorithm (the actual common base of MD5/SHA1/SHA256) rather than Object, so
        ' ComputeHash() below is a normal virtual call instead of a late-bound (reflection) dispatch -
        ' this runs once per file during a folder-wide hash scan.
        Dim HashGenerator As HashAlgorithm
        Select Case StrHashType
            Case "md5"
                HashGenerator = MD5.Create()

            Case "sha1"
                HashGenerator = SHA1.Create()

            Case "sha256"
                HashGenerator = SHA256.Create()

            Case Else

                MdlZTStudio.HandledError("MdlTests", "GenerateHash", "Unknown type of hash: " & StrHashType, False, Nothing)
                Return Nothing

        End Select

        ' HashGenerator (a HashAlgorithm) is IDisposable; Finally guarantees it's disposed whether
        ' this returns normally or an exception propagates out of it, without changing whether/how
        ' that exception propagates.
        Try

            ' Declaring a variable to be an array of bytes
            Dim HashValue() As Byte

            ' Creating a FileStream for the file passed as a parameter.
            ' Wrapped in a Using block so the file handle is always released, even if ComputeHash throws
            ' (e.g. the file gets deleted/locked by another process mid-read during a folder-wide scan).
            Using FileStream As FileStream = File.OpenRead(StrFileName)

                ' Positioning the cursor at the beginning of stream
                FileStream.Position = 0
                ' Calculating the hash of the file
                HashValue = HashGenerator.ComputeHash(FileStream)

            End Using

            ' The array of bytes is converted into hexadecimal before it can be read easily
            Dim ObjHash = PrintByteArray(HashValue)

            ' The hash is returned
            Return ObjHash

        Finally
            HashGenerator.Dispose()
        End Try

    End Function

    ''' <summary>
    ''' Traverse the array of bytes and converting each byte in hexadecimal
    ''' </summary>
    ''' <param name="array">Byte array</param>
    ''' <returns></returns>
    Public Function PrintByteArray(ByVal Array() As Byte) As String

        Dim hex_value As String = ""

        ' Traverse the array of bytes
        Dim I As Integer
        For I = 0 To Array.Length - 1

            ' Convert each byte in hexadecimal
            hex_value += Array(I).ToString("X2")

        Next I

        ' Return the string in lowercase
        Return hex_value.ToLower

    End Function

    ''' <summary>
    ''' Checks whether ZT Studio still reads and writes files correctly. Uses its own generated graphics in a temporary folder.
    ''' </summary>
    Public Function RunSelfTest() As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()

                Dim ObjResult As New ClsBatchResult("Self test")
                Dim StrFolder As String = Path.Combine(Path.GetTempPath(), "ZTStudio_" & Guid.NewGuid().ToString("N"))

                ' ZT Studio closes after the self test, so there's no need to restore these settings
                Cfg_Path_Root = StrFolder
                Cfg_Convert_FileNameDelimiter = "_"
                Cfg_Convert_StartIndex = 0
                Cfg_Convert_DeleteOriginal = 0
                Cfg_Convert_Overwrite = 1
                Cfg_Convert_SharedPalette = 1
                Cfg_Export_ZT1_Ani = 1
                Cfg_Export_PNG_RenderBGFrame = 0
                Cfg_Export_PNG_RenderBGZT1 = 0
                Cfg_Export_PNG_TransparentBG = 1
                Cfg_Palette_ReservedColors = 0
                Cfg_Grid_NumPixels = 256
                EditorBgGraphic = New ClsGraphic(Nothing)

                Dim DictTests As New Dictionary(Of String, Action) From {
                    {"Frames", AddressOf TestFrames},
                    {"Damaged files", AddressOf TestDamagedFiles},
                    {"Editing the color palette", AddressOf TestPalette},
                    {"Color quantization", AddressOf TestQuantization},
                    {"Conversion to PNG files and back", AddressOf TestConversions},
                    {"Shared color palette", AddressOf TestSharedPalette},
                    {"Optimize", AddressOf TestOptimize},
                    {"Shadow format", AddressOf TestShadowFormat},
                    {".ani files", AddressOf TestAniFile},
                    {"Batch offset fix", AddressOf TestOffsetFix}
                }

                Try
                    MdlBatch.Run(ObjResult, DictTests.Keys.ToList(), Function(t) t,
                        Function(StrTest As String) As String

                            ' Each test starts with an empty folder
                            If Directory.Exists(StrFolder) = True Then
                                Directory.Delete(StrFolder, True)
                            End If
                            Directory.CreateDirectory(StrFolder & "\objects\test\idle")
                            DictTests(StrTest)()
                            Return Nothing

                        End Function,
                        False, Nothing, Nothing)
                Finally
                    Directory.Delete(StrFolder, True)
                End Try

                Return ObjResult

            End Function)

    End Function

    ''' <summary>
    ''' Raises an error if a condition is not met
    ''' </summary>
    Private Sub Check(BlnCondition As Boolean, StrMessage As String)
        If BlnCondition = False Then
            Throw New InvalidDataException(StrMessage)
        End If
    End Sub

    ''' <summary>
    ''' Creates a graphic with predictable contents: moving noise, black outlines and different sizes.
    ''' </summary>
    ''' <param name="IntFrames">Number of frames, without the background frame</param>
    ''' <param name="BlnBackground">Add a background frame</param>
    Private Function CreateGraphic(IntFrames As Integer, BlnBackground As Boolean) As ClsGraphic

        Dim ObjRandom As New Random(1)
        Dim ObjGraphic As New ClsGraphic(Nothing)

        ObjGraphic.ColorPalette.Colors.Add(Color.FromArgb(255, 0, 255), False)
        ObjGraphic.ColorPalette.Colors.Add(Color.Black, False)
        For IntColor As Integer = 2 To 99
            ObjGraphic.ColorPalette.Colors.Add(Color.FromArgb(IntColor * 2, 255 - IntColor, IntColor), False)
        Next

        For IntFrame As Integer = 0 To IntFrames - If(BlnBackground, 0, 1)

            Dim IntWidth As Integer = 40 + IntFrame * 3
            Dim IntHeight As Integer = 30 + IntFrame * 2
            Dim ArrPixels(IntWidth * IntHeight - 1) As Byte

            For IntPixel As Integer = 0 To ArrPixels.Length - 1
                Dim IntX As Integer = IntPixel Mod IntWidth
                Dim IntY As Integer = IntPixel \ IntWidth
                If IntX = 0 Or IntY = 0 Or IntX = IntWidth - 1 Or IntY = IntHeight - 1 Then
                    ArrPixels(IntPixel) = 1
                ElseIf ObjRandom.Next(3) > 0 Then
                    ArrPixels(IntPixel) = CByte(ObjRandom.Next(1, 100))
                End If
            Next

            Dim ObjFrame As New ClsFrame(ObjGraphic)
            ObjFrame.SetPixels(ArrPixels, IntWidth, IntHeight, 20 - IntFrame * 30, 15 + IntFrame, False)
            ObjGraphic.Frames.Add(ObjFrame, False)

        Next

        ObjGraphic.HasBackgroundFrame = If(BlnBackground, CByte(1), CByte(0))
        ObjGraphic.AnimationSpeed = 77
        Return ObjGraphic

    End Function

    Private Function ReadGraphic(StrFileName As String) As ClsGraphic
        Dim ObjGraphic As New ClsGraphic(Nothing)
        ObjGraphic.Read(StrFileName)
        Return ObjGraphic
    End Function

    Private Sub CheckEqual(ObjFirst As ClsGraphic, ObjSecond As ClsGraphic, StrMessage As String)
        Dim ObjComparison As ClsComparison = MdlCompare.Compare(ObjFirst, ObjSecond)
        Check(ObjComparison.IsEqual, StrMessage & ": " & ObjComparison.GetSummary())
    End Sub

    Private Sub TestFrames()

        Dim ObjRandom As New Random(2)

        For Each BlnShadow As Boolean In {False, True}
            For Each ObjSize As Size In {New Size(1, 1), New Size(255, 3), New Size(256, 3), New Size(600, 300), New Size(5, 1000)}
                For Each IntVisible As Integer In {0, 1, 50, 99, 100}

                    Dim ArrPixels(ObjSize.Width * ObjSize.Height - 1) As Byte
                    For IntPixel As Integer = 0 To ArrPixels.Length - 1
                        If ObjRandom.Next(100) < IntVisible Then
                            ArrPixels(IntPixel) = If(BlnShadow, CByte(1), CByte(ObjRandom.Next(1, 256)))
                        End If
                    Next

                    Dim ArrFrame As Byte() = MdlFormat.EncodeFrame(ArrPixels, ObjSize.Width, ObjSize.Height, -700, 32767, {1, 0}, BlnShadow)

                    Check(MdlFormat.GetFrameSize(ArrFrame) = ObjSize, "Wrong size")
                    Check(MdlFormat.IsShadowFrame(ArrFrame) = BlnShadow, "Wrong format")
                    Check(MdlFormat.ReadInt16(ArrFrame, 6) = -700 And MdlFormat.ReadInt16(ArrFrame, 4) = 32767, "Wrong offsets")
                    Check(MdlFormat.DecodeFrame(ArrFrame).SequenceEqual(ArrPixels), "Different pixels: " & ObjSize.ToString() & ", " & IntVisible & "% visible, shadow format = " & BlnShadow)

                Next
            Next
        Next

    End Sub

    Private Sub TestDamagedFiles()

        Dim StrFileName As String = Cfg_Path_Root & "\objects\test\idle\n"
        CreateGraphic(1, False).Write(StrFileName)
        Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)

        For IntLength As Integer = 0 To ArrBytes.Length - 1 Step 7

            File.WriteAllBytes(StrFileName, ArrBytes.Take(IntLength).ToArray())
            Dim BlnError As Boolean = False
            Try
                ReadGraphic(StrFileName)
            Catch ex As ZTStudioFileFormatException
                BlnError = True
            End Try
            Check(BlnError, "No error for a file with only " & IntLength & " of " & ArrBytes.Length & " bytes")

        Next

        ' Extra bytes should not matter
        File.WriteAllBytes(StrFileName, ArrBytes.Concat({1, 2, 3}).ToArray())
        ReadGraphic(StrFileName)

        ' The previous contents should not be lost if saving fails
        File.WriteAllBytes(StrFileName, ArrBytes)
        Dim ObjGraphic As ClsGraphic = ReadGraphic(StrFileName)
        ObjGraphic.Frames.Add(New ClsFrame(ObjGraphic), False)
        Try
            ObjGraphic.Write(StrFileName)
            Check(False, "A frame without image was saved")
        Catch ex As ZTStudioFileFormatException
        End Try
        Check(File.ReadAllBytes(StrFileName).SequenceEqual(ArrBytes), "The file changed after a failed save")

    End Sub

    Private Sub TestPalette()

        Dim ObjOriginal As ClsGraphic = CreateGraphic(2, True)
        Dim ObjGraphic As ClsGraphic = CreateGraphic(2, True)

        ObjGraphic.ColorPalette.AddColorAt(5, Color.White)
        CheckEqual(ObjOriginal, ObjGraphic, "After adding a color")

        ObjGraphic.ColorPalette.MoveColorTo(1, 50)
        ObjGraphic.ColorPalette.MoveColorTo(90, 2)
        CheckEqual(ObjOriginal, ObjGraphic, "After moving colors")

        ObjGraphic.ColorPalette.ReplaceColorAt(50, Color.Red)
        Check(MdlCompare.Compare(ObjOriginal, ObjGraphic).IsEqual = False, "Replacing a color is not visible")

    End Sub

    Private Sub TestQuantization()

        Dim ObjPalette As New ClsPalette(Nothing)
        ObjPalette.Colors.Add(Color.FromArgb(100, 100, 101), False)
        For IntColor As Integer = 1 To 255
            ObjPalette.Colors.Add(Color.FromArgb(IntColor, IntColor, IntColor), False)
        Next

        Cfg_Palette_Quantization = 1
        Dim IntIndex As Integer = ObjPalette.GetColorIndex(Color.FromArgb(40, 42, 41))
        Cfg_Palette_Quantization = 0
        Check(Math.Abs(IntIndex - 41) <= 1, "Dark gray was replaced by color " & IntIndex)

        Dim BlnError As Boolean = False
        Try
            ObjPalette.GetColorIndex(Color.FromArgb(90, 80, 70))
        Catch ex As Exception
            BlnError = True
        End Try
        Check(BlnError, "No error if the palette is full")

    End Sub

    Private Sub TestConversions()

        Dim StrFileName As String = Cfg_Path_Root & "\objects\test\idle\n"

        For Each BlnBackground As Boolean In {False, True}

            Dim ObjOriginal As ClsGraphic = CreateGraphic(3, BlnBackground)

            For Each BytIndexed As Byte In {CByte(0), CByte(1)}
                For IntCrop As Integer = 0 To 3
                    For Each BytInfo As Byte In {CByte(0), CByte(1)}

                        Cfg_Export_PNG_Indexed = BytIndexed
                        Cfg_Export_PNG_CanvasSize = IntCrop
                        Cfg_Export_PNG_WriteInfo = BytInfo

                        ObjOriginal.Write(StrFileName)
                        MdlTasks.ConvertFileZT1ToPNG(StrFileName)
                        File.Delete(StrFileName)
                        File.Delete(StrFileName & ".pal")
                        MdlTasks.ConvertFilePNGToZT1(StrFileName)

                        Dim ObjConverted As ClsGraphic = ReadGraphic(StrFileName)

                        ' Without details, the speed is not known, and only two crop methods keep the position
                        If BytInfo = 0 Then
                            Check(ObjConverted.Frames.Count = ObjOriginal.Frames.Count And ObjConverted.HasBackgroundFrame = ObjOriginal.HasBackgroundFrame, "Wrong number of frames")
                            ObjConverted.AnimationSpeed = ObjOriginal.AnimationSpeed
                            If IntCrop = 1 Or IntCrop = 2 Then
                                For IntFrame As Integer = 0 To ObjOriginal.Frames.Count - 1
                                    Check(ObjOriginal.Frames(IntFrame).GetCoreImageBitmap().Bits.SequenceEqual(ObjConverted.Frames(IntFrame).GetCoreImageBitmap().Bits), "Different pixels, crop method " & IntCrop)
                                Next
                                Continue For
                            End If
                        End If

                        CheckEqual(ObjOriginal, ObjConverted, "Crop method " & IntCrop & ", color palette in PNG files = " & BytIndexed & ", details = " & BytInfo & ", background frame = " & BlnBackground)

                    Next
                Next
            Next

            For Each StrPng As String In Directory.GetFiles(Path.GetDirectoryName(StrFileName))
                File.Delete(StrPng)
            Next

        Next

        Cfg_Export_PNG_Indexed = 0
        Cfg_Export_PNG_WriteInfo = 0

    End Sub

    Private Sub TestSharedPalette()

        Dim StrFolder As String = Cfg_Path_Root & "\objects\test\idle\"
        Dim StrPalette As String = Cfg_Path_Root & "\objects\test\test.pal"

        ' A palette with only a few of the colors
        Dim ObjPalette As New ClsPalette(Nothing)
        ObjPalette.Colors.AddRange({Color.FromArgb(255, 0, 255), Color.White, Color.Black}, False)
        ObjPalette.WritePal(StrPalette, True)

        Cfg_Export_PNG_CanvasSize = 3
        Dim ObjOriginal As ClsGraphic = CreateGraphic(2, True)
        For Each StrView As String In {"NE", "SE", "SW", "NW"}
            ObjOriginal.Write(StrFolder & StrView)
            MdlTasks.ConvertFileZT1ToPNG(StrFolder & StrView)
            File.Delete(StrFolder & StrView)
            File.Delete(StrFolder & StrView & ".pal")
        Next

        Dim ObjResult As ClsBatchResult = MdlTasks.ConvertFolderPNGToZT1(Cfg_Path_Root).Result
        Check(ObjResult.IsSuccess And ObjResult.Succeeded.Count = 4, ObjResult.GetSummary())

        For Each StrView As String In {"NE", "SE", "SW", "NW"}
            Dim ObjGraphic As ClsGraphic = ReadGraphic(StrFolder & StrView)
            Check(ObjGraphic.GetPaletteName() = "objects/test/test.pal", "The shared palette was not used")
            ObjGraphic.AnimationSpeed = ObjOriginal.AnimationSpeed
            CheckEqual(ObjOriginal, ObjGraphic, "View " & StrView)
        Next

        ObjPalette.ReadPal(StrPalette)
        Check(ObjPalette.Colors(1).ToArgb() = Color.White.ToArgb() And ObjPalette.Colors(2).ToArgb() = Color.Black.ToArgb(), "The existing colors were moved")

        ObjResult = MdlValidate.Validate(Cfg_Path_Root).Result
        Check(ObjResult.IsSuccess And ObjResult.Messages.Count = 0, ObjResult.GetSummary())

    End Sub

    Private Sub TestOptimize()

        ' The same background in each frame, with a small moving part
        Dim ObjOriginal As ClsGraphic = CreateGraphic(1, False)
        Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(ObjOriginal.Frames(0).CoreImageBytes)
        For IntFrame As Integer = 1 To 4
            Dim ArrFrame As Byte() = DirectCast(ArrPixels.Clone(), Byte())
            ArrFrame(500 + IntFrame) = 5
            Dim ObjFrame As New ClsFrame(ObjOriginal)
            ObjFrame.SetPixels(ArrFrame, 40, 30, 20, 15, False)
            ObjOriginal.Frames.Add(ObjFrame, False)
        Next

        Dim StrFileName As String = Cfg_Path_Root & "\objects\test\idle\n"
        ObjOriginal.Write(StrFileName)

        Dim ObjGraphic As ClsGraphic = ReadGraphic(StrFileName)
        Check(ObjGraphic.Optimize(True) > 0 And ObjGraphic.HasBackgroundFrame = 1, "The graphic did not become smaller")
        ObjGraphic.Write(StrFileName)

        ObjGraphic = ReadGraphic(StrFileName)
        For IntFrame As Integer = 0 To 4
            Using BmFirst As ClsDirectBitmap = MdlCompare.Render(ObjOriginal, IntFrame), BmSecond As ClsDirectBitmap = MdlCompare.Render(ObjGraphic, IntFrame), BmDifferences As ClsDirectBitmap = MdlCompare.GetDifferences(BmFirst, BmSecond)
                Check(BmDifferences.Bits.All(Function(i) i = 0), "Frame " & (IntFrame + 1) & " looks different")
            End Using
        Next

    End Sub

    Private Sub TestShadowFormat()

        Dim ObjGraphic As ClsGraphic = CreateGraphic(1, False)
        Check(ObjGraphic.CanUseShadowFormat() = False, "The shadow format does not support colors")

        For IntColor As Integer = 1 To ObjGraphic.ColorPalette.Colors.Count - 1
            ObjGraphic.ColorPalette.ReplaceColorAt(IntColor, Color.Black)
        Next

        Dim StrFileName As String = Cfg_Path_Root & "\objects\test\idle\n"
        ObjGraphic.Write(StrFileName)
        Dim ObjShadow As ClsGraphic = ReadGraphic(StrFileName)
        ObjShadow.SetShadowFormat(True)
        ObjShadow.Write(StrFileName)
        ObjShadow = ReadGraphic(StrFileName)
        Check(ObjShadow.Frames(0).IsShadowFormat, "The shadow format was not saved")
        CheckEqual(ObjGraphic, ObjShadow, "Shadow format")

        ObjShadow.SetShadowFormat(False)
        CheckEqual(ObjGraphic, ObjShadow, "Regular format")

    End Sub

    Private Sub TestAniFile()

        Dim StrFolder As String = Cfg_Path_Root & "\objects\test\idle"
        For Each StrView As String In {"N", "H", "S", "G"}
            CreateGraphic(1, False).Write(StrFolder & "\" & StrView)
        Next

        Dim ObjAniFile As New ClsAniFile(ClsAniFile.GetFileName(StrFolder))
        ObjAniFile.CreateAniConfig()
        ObjAniFile = ClsAniFile.Read(ObjAniFile.FileName)

        Check(String.Join(",", ObjAniFile.Views) = "N,H,S,G", "Wrong views: " & String.Join(",", ObjAniFile.Views))
        Check(String.Join("/", ObjAniFile.RelativeDirectories) = "objects/test/idle", "Wrong folder")
        Check(ObjAniFile.X0 = -20 And ObjAniFile.Y0 = -15 And ObjAniFile.X1 = 20 And ObjAniFile.Y1 = 15, "Wrong size")

    End Sub

    Private Sub TestOffsetFix()

        Dim StrFileName As String = Cfg_Path_Root & "\objects\test\idle\n"
        CreateGraphic(3, True).Write(StrFileName)
        Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)

        Check(MdlTasks.BatchOffsetFixFolderZT1(Cfg_Path_Root, New Point(300, -20)).Result.IsSuccess, "The offsets could not be changed")
        Dim ObjGraphic As ClsGraphic = ReadGraphic(StrFileName)
        Check(ObjGraphic.Frames(1).OffsetX = 290 And ObjGraphic.Frames(1).OffsetY = -4, "Wrong offsets")

        MdlTasks.BatchOffsetFixFolderZT1(Cfg_Path_Root, New Point(-300, 20)).Wait()
        Check(File.ReadAllBytes(StrFileName).SequenceEqual(ArrBytes), "The file is not the same after moving it back")

        ' Nothing should change if an offset is not possible
        Check(MdlTasks.BatchOffsetFixFolderZT1(Cfg_Path_Root, New Point(32760, 0)).Result.IsSuccess = False, "An invalid offset was accepted")
        Check(File.ReadAllBytes(StrFileName).SequenceEqual(ArrBytes), "The file changed after an error")

    End Sub

End Module

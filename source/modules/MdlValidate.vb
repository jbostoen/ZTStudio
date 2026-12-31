Imports System.IO
Imports System.Text.RegularExpressions
Imports System.Threading

''' <summary>
''' Checks whether files can be used in the game
''' </summary>
Module MdlValidate

    ''' <summary>
    ''' Checks all ZT1 Graphics, color palettes and .ani files in a folder, or a single graphic.
    ''' Files with errors are failures. Warnings are messages.
    ''' </summary>
    ''' <param name="StrPath">Folder (recursive) or file</param>
    Public Function Validate(StrPath As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)
        Return MdlBatch.RunInBackground(Function() ValidateCore(StrPath, ObjProgress, ObjCancellationToken))
    End Function

    Private Function ValidateCore(StrPath As String, ObjProgress As IProgress(Of Integer), ObjCancellationToken As CancellationToken) As ClsBatchResult

        Dim ObjResult As New ClsBatchResult("Validate")
        Dim LstFiles As Generic.List(Of String)

        If File.Exists(StrPath) = True Then
            LstFiles = New Generic.List(Of String) From {StrPath}
        Else

            LstFiles = MdlBatch.FindGraphics(StrPath, ObjResult)
            LstFiles.AddRange(MdlBatch.FindFiles(StrPath, ".pal"))
            LstFiles.AddRange(MdlBatch.FindFiles(StrPath, ".ani"))

            For Each StrFolder As String In LstFiles.Select(Function(f) Path.GetDirectoryName(f)).Distinct()
                Dim StrName As String = Path.GetFileName(StrFolder)
                If StrFolder <> StrPath AndAlso (StrName.Length > 8 Or Regex.IsMatch(StrName, "^[a-zA-Z0-9_-]+$") = False) Then
                    ObjResult.AddMessage("Warning: " & StrFolder & ": a folder name should have at most 8 characters: letters, numbers, - or _.")
                End If
            Next

        End If

        MdlBatch.Run(ObjResult, LstFiles, Function(f) f,
            Function(StrFileName As String) As String

                Dim LstWarnings As New Generic.List(Of String)
                Dim LstErrors As New Generic.List(Of String)

                Select Case Path.GetExtension(StrFileName).ToLower()
                    Case ".pal" : ValidatePalette(StrFileName, LstWarnings)
                    Case ".ani" : ValidateAniFile(StrFileName, LstErrors, LstWarnings)
                    Case Else : ValidateGraphic(StrFileName, LstErrors, LstWarnings)
                End Select

                For Each StrWarning As String In LstWarnings
                    ObjResult.AddMessage("Warning: " & StrFileName & ": " & StrWarning)
                Next

                If LstErrors.Count > 0 Then
                    Throw New InvalidDataException(String.Join(" ", LstErrors))
                End If

                Return Nothing

            End Function,
            True, ObjProgress, ObjCancellationToken)

        ObjResult.Messages.Sort(StringComparer.OrdinalIgnoreCase)
        Return ObjResult

    End Function

    Private Sub ValidatePalette(StrFileName As String, LstWarnings As Generic.List(Of String))

        ' Raises an error if the file is damaged
        Dim ObjPalette As New ClsPalette(Nothing)
        ObjPalette.ReadPal(StrFileName)

        If ObjPalette.Colors.Count < 2 Then
            LstWarnings.Add("There are no visible colors.")
        End If

    End Sub

    Private Sub ValidateAniFile(StrFileName As String, LstErrors As Generic.List(Of String), LstWarnings As Generic.List(Of String))

        Dim ObjAniFile As ClsAniFile = ClsAniFile.Read(StrFileName)
        Dim StrFolder As String = Cfg_Path_Root & "\" & String.Join("\", ObjAniFile.RelativeDirectories)

        If ObjAniFile.Views.Count = 0 Then
            LstErrors.Add("There are no views (animation = ...).")
        End If

        If Directory.Exists(StrFolder) = False Then
            LstErrors.Add("The folder '" & String.Join("\", ObjAniFile.RelativeDirectories) & "' does not exist in the root folder.")
            Exit Sub
        End If

        For Each StrView As String In ObjAniFile.Views
            If File.Exists(StrFolder & "\" & StrView) = False Then
                LstErrors.Add("View " & StrView & " does not exist.")
            End If
        Next

        If ObjAniFile.X1 <= ObjAniFile.X0 Or ObjAniFile.Y1 <= ObjAniFile.Y0 Then
            LstErrors.Add("The size (x0, y0, x1, y1) is not valid.")
        End If

        For Each StrView As String In ClsAniFile.GetViews(StrFolder)
            If ObjAniFile.Views.Contains(StrView, StringComparer.OrdinalIgnoreCase) = False Then
                LstWarnings.Add("View " & StrView & " exists, but it's not mentioned in this file.")
            End If
        Next

    End Sub

    ''' <summary>
    ''' Checks a ZT1 Graphic. An error is raised if the structure of the file is not right.
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    ''' <param name="LstErrors">Receives problems which prevent the graphic from being shown correctly</param>
    ''' <param name="LstWarnings">Receives other problems</param>
    Public Sub ValidateGraphic(StrFileName As String, LstErrors As Generic.List(Of String), LstWarnings As Generic.List(Of String))

        Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)
        Dim ObjLayout As ClsGraphicLayout = MdlFormat.ParseGraphic(ArrBytes)
        LstWarnings.AddRange(ObjLayout.Warnings)

        Dim ObjPalette As New ClsPalette(Nothing)

        If ObjLayout.PaletteName.Contains("\") = True Then
            LstWarnings.Add("The path of the color palette contains \ instead of /.")
        End If

        Try
            ObjPalette.ReadPal(Cfg_Path_Root & "\" & ObjLayout.PaletteName.Replace("/", "\"))
        Catch ex As Exception
            LstErrors.Add(MdlZTStudio.GetReason(ex))
        End Try

        If ObjLayout.FramePositions.Count - ObjLayout.HasBackgroundFrame < 1 Then
            LstErrors.Add("There are no frames.")
        End If

        If ObjLayout.AnimationSpeed < 1 And ObjLayout.FramePositions.Count - ObjLayout.HasBackgroundFrame > 1 Then
            LstWarnings.Add("The animation speed is " & ObjLayout.AnimationSpeed & ".")
        End If

        For IntFrame As Integer = 0 To ObjLayout.FramePositions.Count - 1

            Dim ArrFrame(ObjLayout.FrameLengths(IntFrame) - 1) As Byte
            Buffer.BlockCopy(ArrBytes, ObjLayout.FramePositions(IntFrame), ArrFrame, 0, ArrFrame.Length)

            Dim LstFrameWarnings As New Generic.List(Of String)

            Try

                Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(ArrFrame, LstFrameWarnings)

                If ObjPalette.Colors.Count > 0 And MdlFormat.IsShadowFrame(ArrFrame) = False And ArrPixels.Length > 0 Then
                    Dim IntHighest As Integer = ArrPixels.Max()
                    If IntHighest >= ObjPalette.Colors.Count Then
                        LstErrors.Add("Frame " & (IntFrame + 1) & ": uses color " & IntHighest & ", but the color palette only has " & ObjPalette.Colors.Count & " colors.")
                    End If
                End If

            Catch ex As InvalidDataException
                LstErrors.Add("Frame " & (IntFrame + 1) & ": " & ex.Message)
            End Try

            For Each StrWarning As String In LstFrameWarnings
                LstWarnings.Add("Frame " & (IntFrame + 1) & ": " & StrWarning)
            Next

        Next

    End Sub

End Module

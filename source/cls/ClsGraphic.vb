Imports System.IO
Imports System.ComponentModel
Imports System.Text

''' <summary>
''' Details about one exported PNG file
''' </summary>
Public Class ClsFrameInfo

    Public Layout As New ClsCanvasLayout
    Public MysteryBytes As Byte() = {1, 0}

End Class

''' <summary>
''' Details about a ZT1 Graphic which can not be stored in PNG files: speed, color palette, position of each frame.
''' Stored in a text file with the name of the graphic and the extension .nfo
''' </summary>
Public Class ClsGraphicInfo

    Private Const StrFirstLine As String = "; Written by ZT Studio."

    Public AnimationSpeed As Integer = Cfg_Frame_DefaultAnimSpeed
    Public PaletteName As String = "" ' Relative to the root folder
    Public ShadowFormat As Boolean = False
    Public Frames As New Dictionary(Of String, ClsFrameInfo)(StringComparer.OrdinalIgnoreCase) ' By file name (no path) of the PNG file

    ''' <summary>
    ''' Writes the details to a file
    ''' </summary>
    ''' <param name="StrFileName">Destination file name</param>
    Public Sub Write(StrFileName As String)

        Dim SbText As New StringBuilder()
        SbText.AppendLine(StrFirstLine & " Used to restore the details below when the PNG files are converted to a ZT1 Graphic.")
        SbText.AppendLine("[Graphic]")
        SbText.AppendLine("animationSpeed=" & Me.AnimationSpeed)
        SbText.AppendLine("palette=" & Me.PaletteName)
        SbText.AppendLine("shadowFormat=" & If(Me.ShadowFormat, "1", "0"))

        ' The origin is the position in the image which matches offset (0, 0)
        For Each ObjFrame As KeyValuePair(Of String, ClsFrameInfo) In Me.Frames
            SbText.AppendLine("[" & ObjFrame.Key & "]")
            SbText.AppendLine("width=" & ObjFrame.Value.Layout.Width)
            SbText.AppendLine("height=" & ObjFrame.Value.Layout.Height)
            SbText.AppendLine("originX=" & ObjFrame.Value.Layout.OriginX)
            SbText.AppendLine("originY=" & ObjFrame.Value.Layout.OriginY)
            SbText.AppendLine("mysteryBytes=" & ObjFrame.Value.MysteryBytes(0).ToString("X2") & " " & ObjFrame.Value.MysteryBytes(1).ToString("X2"))
        Next

        MdlFormat.WriteFile(StrFileName, Encoding.UTF8.GetBytes(SbText.ToString()))

    End Sub

    ''' <summary>
    ''' Whether a file was written by this class. Other programs use the extension .nfo too.
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    Public Shared Function IsInfoFile(StrFileName As String) As Boolean

        If File.Exists(StrFileName) = False Then
            Return False
        End If

        Dim StrLine As String = File.ReadLines(StrFileName).FirstOrDefault()
        Return IsNothing(StrLine) = False AndAlso StrLine.StartsWith(StrFirstLine)

    End Function

    ''' <summary>
    ''' Reads the details from a file
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    ''' <returns>ClsGraphicInfo, or Nothing if the file does not exist</returns>
    Public Shared Function Read(StrFileName As String) As ClsGraphicInfo

        If IsInfoFile(StrFileName) = False Then
            Return Nothing
        End If

        Dim ObjInfo As New ClsGraphicInfo
        Dim ObjFrame As ClsFrameInfo = Nothing

        For Each StrLine As String In File.ReadAllLines(StrFileName)

            StrLine = StrLine.Trim()

            If StrLine.StartsWith("[") And StrLine.EndsWith("]") Then

                Dim StrSection As String = StrLine.Substring(1, StrLine.Length - 2)
                ObjFrame = Nothing
                If StrSection <> "Graphic" Then
                    ObjFrame = New ClsFrameInfo
                    ObjInfo.Frames(StrSection) = ObjFrame
                End If
                Continue For

            End If

            Dim IntSeparator As Integer = StrLine.IndexOf("="c)
            If IntSeparator < 1 Or StrLine.StartsWith(";") = True Then
                Continue For
            End If

            Dim StrKey As String = StrLine.Substring(0, IntSeparator).ToLower()
            Dim StrValue As String = StrLine.Substring(IntSeparator + 1)

            Try

                If IsNothing(ObjFrame) = True Then
                    Select Case StrKey
                        Case "animationspeed" : ObjInfo.AnimationSpeed = CInt(StrValue)
                        Case "palette" : ObjInfo.PaletteName = StrValue
                        Case "shadowformat" : ObjInfo.ShadowFormat = (StrValue = "1")
                    End Select
                Else
                    Select Case StrKey
                        Case "width" : ObjFrame.Layout.Width = CInt(StrValue)
                        Case "height" : ObjFrame.Layout.Height = CInt(StrValue)
                        Case "originx" : ObjFrame.Layout.OriginX = CInt(StrValue)
                        Case "originy" : ObjFrame.Layout.OriginY = CInt(StrValue)
                        Case "mysterybytes" : ObjFrame.MysteryBytes = StrValue.Split(" "c).Select(Function(s) Convert.ToByte(s, 16)).ToArray()
                    End Select
                End If

            Catch ex As Exception
                Throw New ZTStudioFileFormatException("ClsGraphicInfo", "Read", New InvalidDataException("Invalid line in '" & StrFileName & "': " & StrLine, ex))
            End Try

        Next

        Return ObjInfo

    End Function

End Class

''' <summary>
''' Class to handle the main graphic, which consist of one or multiple frames which share the same color palette.
''' </summary>

Public Class ClsGraphic

    Implements INotifyPropertyChanged

    ' This class handles ZT1 graphic files, e.g. "N".
    ' All handling of palette files is done by a different class

    Private ClsGraphic_FileName As String = vbNullString ' File name of graphic
    Private ClsGraphic_Palette As New ClsPalette(Me) ' Main color palette

    Private ClsGraphic_AnimationSpeed As Integer = Cfg_frame_defaultAnimSpeed ' Speed in milliseconds for this animation

    Private ClsGraphic_HasBackgroundFrame As Byte = 0 ' Basic files, FATZ-files with byte 9 = 0: no extra background frame. Byte 9 = 1: graphic contain a background frame.

    Private ClsGraphic_Frames As New List(Of ClsFrame)
    Private ClsGraphic_LastUpdated As String = Now.ToString("yyyyMMddHHmmss") ' For caching purposes for larger frames.
    Private ClsGraphic_SavedState As Byte() = Nothing ' Contents when it was last read or written. Nothing for a new graphic.

    ''' <summary>
    ''' Filename of the ZT1 Graphic. Contrary to a regular filename, it has no file extension.
    ''' </summary>
    ''' <returns>String</returns>
    Public Property FileName As String
        Get
            Return ClsGraphic_FileName
        End Get
        Set(value As String)
            ClsGraphic_FileName = value.ToLower()
            NotifyPropertyChanged("FileName")
        End Set
    End Property

    ''' <summary>
    ''' The color palette used in this graphic and shared among its frames.
    ''' </summary>
    ''' <returns>ClsPalette - color palette</returns>
    Public Property ColorPalette As ClsPalette
        Get
            Return ClsGraphic_Palette
        End Get
        Set(value As ClsPalette)
            ClsGraphic_Palette = value
            NotifyPropertyChanged("ColorPalette")
        End Set
    End Property

    ''' <summary>
    ''' Array of frames (ClsFrame) in this graphic. Includes background frame (as last frame), if present.
    ''' </summary>
    ''' <returns>List(Of ClsFrame) - list of ZT1 frames</returns>
    Public Property Frames As List(Of ClsFrame)
        Get
            Return ClsGraphic_frames
        End Get
        Set(value As List(Of ClsFrame))
            ClsGraphic_frames = value
            NotifyPropertyChanged("Frames")
        End Set
    End Property

    ''' <summary>
    ''' Animation speed of the frame, in milliseconds. How much time passes before the next frame is shown?
    ''' </summary>
    ''' <returns>Integer - number of milli seconds</returns>
    Public Property AnimationSpeed As Integer
        Get
            Return ClsGraphic_animationSpeed
        End Get
        Set(value As Integer)
            ClsGraphic_animationSpeed = value
            NotifyPropertyChanged("AnimationSpeed")
        End Set
    End Property

    ''' <summary>
    ''' <para>Whether this graphic contains an extra background frame.</para>
    ''' <para>In some cases, such as the Restaurant, only changing pixels are in the regular set of frames. The last frame is always rendered as a background in this case.</para>
    ''' </summary>
    ''' <returns></returns>
    ''' <remarks>Kept as a byte for calculations</remarks>
    Public Property HasBackgroundFrame As Byte
        Get
            Return ClsGraphic_HasBackgroundFrame
        End Get
        Set(value As Byte)
            ClsGraphic_HasBackgroundFrame = value
            NotifyPropertyChanged("ExtraFrame")
        End Set
    End Property

    ''' <summary>
    ''' Timestamp of last update.
    ''' </summary>
    ''' <returns></returns>
    Public Property LastUpdated As String
        Get
            Return ClsGraphic_lastUpdated
        End Get
        Set(value As String)
            ClsGraphic_lastUpdated = value
            NotifyPropertyChanged("LastUpdated")
        End Set
    End Property

    ''' <summary>
    ''' Reads the graphic (from a file). Nothing changes if the graphic can not be read.
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    ''' <exception cref="ZTStudioFileFormatException">The graphic or its color palette is missing or damaged</exception>
    Public Sub Read(Optional StrFileName As String = vbNullString)

        If StrFileName = vbNullString Then
            StrFileName = Me.FileName
        End If

        MdlZTStudio.Trace(Me.GetType().FullName, "Read", "Reading graphic " & StrFileName & " ...")

        Dim ObjOriginalPalette As ClsPalette = Me.ColorPalette

        Try

            Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)
            Dim ObjLayout As ClsGraphicLayout = MdlFormat.ParseGraphic(ArrBytes)
            Dim LstWarnings As New Generic.List(Of String)(ObjLayout.Warnings)

            ' Read the color palette
            ' Only necessary if it's a different one or if it changed! (optimize performance)
            Dim StrPaletteFileName As String = Cfg_Path_Root & "/" & ObjLayout.PaletteName
            If StrPaletteFileName <> Me.ColorPalette.FileName OrElse Me.ColorPalette.IsChangedOnDisk() = True Then
                Dim ObjPalette As New ClsPalette(Me)
                ObjPalette.ReadPal(StrPaletteFileName)
                ClsGraphic_Palette = ObjPalette
            End If

            Dim LstFrames As New List(Of ClsFrame)

            For IntFrame As Integer = 0 To ObjLayout.FramePositions.Count - 1

                Dim ObjFrame As New ClsFrame(Me)
                Dim ArrFrame(ObjLayout.FrameLengths(IntFrame) - 1) As Byte
                Buffer.BlockCopy(ArrBytes, ObjLayout.FramePositions(IntFrame), ArrFrame, 0, ArrFrame.Length)
                ObjFrame.CoreImageBytes = ArrFrame

                ' Render the bitmap. This also sets offsets etc.
                Dim LstFrameWarnings As New Generic.List(Of String)
                Try
                    ObjFrame.RenderCoreImage(LstFrameWarnings)
                Catch ex As InvalidDataException
                    Throw New InvalidDataException("Frame " & (IntFrame + 1) & " (starts at byte " & ObjLayout.FramePositions(IntFrame) & " of the file): " & ex.Message, ex)
                End Try

                For Each StrWarning As String In LstFrameWarnings
                    LstWarnings.Add("Frame " & (IntFrame + 1) & ": " & StrWarning)
                Next
                LstFrames.Add(ObjFrame, False)

            Next

            If LstFrames.Count - ObjLayout.HasBackgroundFrame < 1 Then
                Throw New InvalidDataException("There are no frames in this graphic.")
            End If

            For Each StrWarning As String In LstWarnings
                MdlZTStudio.Log(ZTStudioLogLevel.Information, Me.GetType().FullName, "Read", StrFileName & ": " & StrWarning)
            Next

            ' No more errors possible. Set the background frame together with the frames, before the user interface is updated.
            ClsGraphic_FileName = StrFileName.ToLower()
            ClsGraphic_HasBackgroundFrame = ObjLayout.HasBackgroundFrame
            ClsGraphic_AnimationSpeed = ObjLayout.AnimationSpeed
            Me.Frames = LstFrames
            Me.LastUpdated = Now.ToString("yyyyMMddHHmmss")
            ClsGraphic_SavedState = Me.GetState()

        Catch ex As Exception

            ' A malformed/corrupt/truncated ZT1 Graphic file is an expected possible failure
            ' (bad user input), not a genuine programming bug.
            ClsGraphic_Palette = ObjOriginalPalette
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "Read", New InvalidDataException("Could not read ZT1 Graphic '" & StrFileName & "': " & MdlZTStudio.GetReason(ex), ex))

        End Try

    End Sub

    ''' <summary>
    ''' Name of the color palette as it's written in the graphic: relative to the root folder, with forward slashes.
    ''' </summary>
    Public Function GetPaletteName() As String

        Dim StrPalette As String = Strings.Replace(Me.ColorPalette.FileName, "\", "/")
        Dim StrRoot As String = Strings.Replace(Cfg_Path_Root, "\", "/").TrimEnd("/"c) & "/"

        If StrPalette.StartsWith(StrRoot, StringComparison.OrdinalIgnoreCase) = False Then
            Throw New InvalidOperationException("The color palette '" & Me.ColorPalette.FileName & "' is not in the root folder '" & Cfg_Path_Root & "'. The game would not find it.")
        End If

        Return StrPalette.Substring(StrRoot.Length)

    End Function

    ''' <summary>
    ''' Returns the contents of the ZT1 Graphic file
    ''' </summary>
    ''' <param name="StrPaletteName">Name of the color palette, relative to the root folder</param>
    Public Function ToBytes(StrPaletteName As String) As Byte()

        Dim LstBytes As New Generic.List(Of Byte)

        ' === Always ZTAF? Or background frame ===
        If (Me.HasBackgroundFrame = 1 Or Cfg_Export_ZT1_AlwaysAddZTAFBytes = 1) Then

            ' "FATZ" - reversed hex for Zoo  Tycoon Animation File.
            ' If the file is marked FATZ, then there are two possibilities.
            ' Either there's an extra frame (background), e.g. for the restaurant;
            ' or there simply isn't. This is reflected in the 9th byte
            LstBytes.AddRange({&H46, &H41, &H54, &H5A, 0, 0, 0, 0, Me.HasBackgroundFrame})

        End If

        MdlFormat.AddInt32(LstBytes, Me.AnimationSpeed)

        ' Length includes the null character
        Dim ArrPaletteName As Byte() = Encoding.Default.GetBytes(StrPaletteName)
        MdlFormat.AddInt32(LstBytes, ArrPaletteName.Length + 1)
        LstBytes.AddRange(ArrPaletteName)
        LstBytes.Add(0)

        MdlFormat.AddInt32(LstBytes, Me.Frames.Count - Me.HasBackgroundFrame)

        ' The ZT1 Graphic format expects to specify FIRST how many bytes there are for the frame
        For Each ObjFrame As ClsFrame In Me.Frames
            MdlFormat.AddInt32(LstBytes, ObjFrame.CoreImageBytes.Length)
            LstBytes.AddRange(ObjFrame.CoreImageBytes)
        Next

        Return LstBytes.ToArray()

    End Function

    ''' <summary>
    ''' Writing/saving a ZT1 Graphic File
    ''' </summary>
    ''' <param name="StrFileName">Destination file name</param>
    ''' <param name="BlnOverwrite">Overwrite without warning</param>
    ''' <exception cref="ZTStudioFileFormatException">The graphic could not be written. An existing graphic did not change.</exception>
    Public Sub Write(Optional StrFileName As String = vbNullString, Optional BlnOverwrite As Boolean = True)

        Dim StrOriginalFileName As String = ClsGraphic_FileName
        Dim StrOriginalPalette As String = Me.ColorPalette.FileName

        Try

            If StrFileName <> vbNullString Then
                ClsGraphic_FileName = StrFileName.ToLower()
            End If

            MdlZTStudio.Trace(Me.GetType().FullName, "Write", "Outputting to " & Me.FileName)

            ' 20190815: Set default .pal filename, even if it doesn't exist (for when 'write' occurs)
            If Me.ColorPalette.FileName = vbNullString Then
                Me.ColorPalette.FileName = Me.FileName & ".pal"
            End If

            If BlnOverwrite = False AndAlso File.Exists(Me.FileName) = True Then
                Throw New IOException("There is already a file at this location.")
            End If

            If Me.Frames.Count - Me.HasBackgroundFrame < 1 Then
                Throw New InvalidOperationException("At least one frame is needed" & If(Me.HasBackgroundFrame = 1, ", in addition to the background frame.", "."))
            End If

            For IntFrame As Integer = 0 To Me.Frames.Count - 1
                If Me.Frames(IntFrame).CoreImageBytes.Length = 0 Then
                    Throw New InvalidOperationException("Frame " & (IntFrame + 1) & " does not have an image yet.")
                End If
            Next

            ' All data is prepared before any file is changed
            Dim ArrBytes As Byte() = Me.ToBytes(Me.GetPaletteName())

            ' Do not forget: color palette must also be created!
            ' For a shared palette, this is only done if colors were added to it. The existing colors keep the same index,
            ' so other graphics which use this palette don't notice this. The palette goes first: the graphic needs its colors.
            If Me.ColorPalette.FileName.Equals(Me.FileName & ".pal", StringComparison.OrdinalIgnoreCase) = True OrElse Me.ColorPalette.HasAddedColors = True OrElse File.Exists(Me.ColorPalette.FileName) = False Then
                Me.ColorPalette.WritePal(Me.ColorPalette.FileName, True)
            End If

            MdlFormat.WriteFile(Me.FileName, ArrBytes)
            ClsGraphic_SavedState = Me.GetState()

            MdlZTStudio.Trace(Me.GetType().FullName, "Write", "Output complete")

        Catch ex As Exception

            Dim StrDestination As String = Me.FileName
            ClsGraphic_FileName = StrOriginalFileName
            Me.ColorPalette.FileName = StrOriginalPalette
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "Write", New IOException("Could not write ZT1 Graphic '" & StrDestination & "': " & MdlZTStudio.GetReason(ex), ex))

        End Try

    End Sub

    ''' <summary>
    ''' Everything which would be saved
    ''' </summary>
    Private Function GetState() As Byte()

        Dim LstBytes As New Generic.List(Of Byte)(Me.ToBytes(""))
        For Each ObjColor As Color In Me.ColorPalette.Colors
            MdlFormat.AddInt32(LstBytes, ObjColor.ToArgb())
        Next
        Return LstBytes.ToArray()

    End Function

    ''' <summary>
    ''' Whether the graphic or its colors changed since it was read or written
    ''' </summary>
    Public Function HasUnsavedChanges() As Boolean

        If IsNothing(ClsGraphic_SavedState) = True Then
            Return Me.Frames.Any(Function(f) f.CoreImageBytes.Length > 0)
        End If

        Return Me.GetState().SequenceEqual(ClsGraphic_SavedState) = False

    End Function

    ''' <summary>
    ''' Just an event
    ''' </summary>
    ''' <param name="sender"></param>
    ''' <param name="e"></param>
    Public Event PropertyChanged(sender As Object, e As PropertyChangedEventArgs) Implements INotifyPropertyChanged.PropertyChanged

    ''' <summary>
    ''' Some updates to the graphic object should result in an update of displayed information.
    ''' </summary>
    ''' <param name="StrProperty"></param>
    Private Sub NotifyPropertyChanged(ByVal StrProperty As String)

        ' This will trigger a refresh if it's the main graphic. Other graphics (background tasks, comparisons) are not shown there.
        If BlnTaskRunning = False And Me Is EditorGraphic And StrProperty <> "FileName" Then
            MdlZTStudioUI.UpdateFrameInfo("Property of graphic changed: " & StrProperty)
        End If

    End Sub

    ''' <summary>
    ''' On initializing, set parent of color palette
    ''' </summary>
    Public Sub New(ObjPalette As ClsPalette)

        If IsNothing(ObjPalette) = False Then

            Me.ColorPalette = ObjPalette

        End If

        ' Make sure the color palette knows this graphic is it's parent
        ' (not remembered by the actual .pal file)
        Me.ColorPalette.Parent = Me


    End Sub

    ''' <summary>
    ''' Whether each frame only has black pixels, so the compressed shadow format of Marine Mania can be used.
    ''' </summary>
    Public Function CanUseShadowFormat() As Boolean

        Dim BlnVisible As Boolean = False

        For Each ObjFrame As ClsFrame In Me.Frames

            Dim BmImage As ClsDirectBitmap = ObjFrame.GetCoreImageBitmap()
            If IsNothing(BmImage) = True Then
                Return False
            End If

            For Each IntArgb As Integer In BmImage.Bits
                If IntArgb <> 0 And IntArgb <> &HFF000000 Then
                    Return False
                End If
                BlnVisible = BlnVisible Or IntArgb <> 0
            Next

        Next

        Return BlnVisible

    End Function

    ''' <summary>
    ''' Changes all frames to the compressed shadow format, or back to the regular format.
    ''' </summary>
    ''' <param name="BlnShadow">Use the shadow format</param>
    Public Sub SetShadowFormat(BlnShadow As Boolean)

        If BlnShadow = True AndAlso Me.CanUseShadowFormat() = False Then
            Throw New InvalidOperationException("The shadow format only supports black pixels. This graphic has other colors, or a frame without image.")
        End If

        For Each ObjFrame As ClsFrame In Me.Frames

            If ObjFrame.IsShadowFormat = BlnShadow Then
                Continue For
            End If

            Dim ObjSize As Size = MdlFormat.GetFrameSize(ObjFrame.CoreImageBytes)
            Dim BytIndex As Byte = If(BlnShadow, CByte(1), CByte(Me.ColorPalette.GetColorIndex(Color.Black.ToArgb(), True, False)))
            Dim ArrPixels As Byte() = Array.ConvertAll(MdlFormat.DecodeFrame(ObjFrame.CoreImageBytes), Function(b) If(b = 0, b, BytIndex))

            ObjFrame.SetPixels(ArrPixels, ObjSize.Width, ObjSize.Height, ObjFrame.OffsetX, ObjFrame.OffsetY, BlnShadow)

        Next

    End Sub

    ''' <summary>
    ''' <para>Makes the graphic smaller, without changing how it looks.</para>
    ''' <para>Removes transparent borders and unused bytes. Pixels which are the same in all frames are moved to a background frame.</para>
    ''' </summary>
    ''' <param name="BlnBackgroundFrame">Try to create a background frame. This is meant for objects, e.g. a building with smoke.</param>
    ''' <returns>Number of bytes which are saved</returns>
    Public Function Optimize(BlnBackgroundFrame As Boolean) As Integer

        If Me.Frames.Count = 0 OrElse Me.Frames.Any(Function(f) f.CoreImageBytes.Length = 0) = True Then
            Throw New InvalidOperationException("All frames need to have an image first.")
        End If

        ' Makes sure all offsets are known
        For Each ObjFrame As ClsFrame In Me.Frames
            ObjFrame.GetCoreImageBitmap()
        Next

        Dim IntOriginalLength As Integer = Me.ToBytes("").Length

        For Each ObjFrame As ClsFrame In Me.Frames
            Dim ArrSmaller As Byte() = CropFrame(ObjFrame, Nothing, Rectangle.Empty)
            If ArrSmaller.Length < ObjFrame.CoreImageBytes.Length Then
                ReplaceBytes(ObjFrame, ArrSmaller)
            End If
        Next

        If BlnBackgroundFrame = True And Me.HasBackgroundFrame = 0 And Me.Frames.Count > 1 Then
            Me.CreateBackgroundFrame()
        End If

        Return IntOriginalLength - Me.ToBytes("").Length

    End Function

    Private Shared Sub ReplaceBytes(ObjFrame As ClsFrame, ArrBytes As Byte())
        ObjFrame.CoreImageBytes = ArrBytes
        ObjFrame.RenderCoreImage()
    End Sub

    ''' <summary>
    ''' Encodes a frame again without transparent borders.
    ''' </summary>
    ''' <param name="ObjFrame">Frame</param>
    ''' <param name="ArrCommonPixels">Pixels to leave out, because they're in the background frame. Nothing if not used.</param>
    ''' <param name="RectCommon">Position and size of the common pixels, relative to offset (0, 0)</param>
    Private Shared Function CropFrame(ObjFrame As ClsFrame, ArrCommonPixels As Byte(), RectCommon As Rectangle) As Byte()

        Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(ObjFrame.CoreImageBytes)
        Dim ObjSize As Size = MdlFormat.GetFrameSize(ObjFrame.CoreImageBytes)

        ' Empty frame
        If ArrPixels.Length = 0 Then
            Return ObjFrame.CoreImageBytes
        End If

        If IsNothing(ArrCommonPixels) = False Then
            For IntPixel As Integer = 0 To ArrPixels.Length - 1
                Dim IntX As Integer = IntPixel Mod ObjSize.Width - ObjFrame.OffsetX - RectCommon.X
                Dim IntY As Integer = IntPixel \ ObjSize.Width - ObjFrame.OffsetY - RectCommon.Y
                If IntX >= 0 AndAlso IntX < RectCommon.Width AndAlso IntY >= 0 AndAlso IntY < RectCommon.Height AndAlso ArrCommonPixels(IntY * RectCommon.Width + IntX) <> 0 Then
                    ArrPixels(IntPixel) = 0
                End If
            Next
        End If

        Return EncodeCropped(ArrPixels, ObjSize.Width, ObjSize.Height, ObjFrame.OffsetX, ObjFrame.OffsetY, ObjFrame.MysteryBytes, ObjFrame.IsShadowFormat)

    End Function

    Private Shared Function EncodeCropped(ArrPixels As Byte(), IntWidth As Integer, IntHeight As Integer, IntOffsetX As Integer, IntOffsetY As Integer, ArrMysteryBytes As Byte(), BlnShadow As Boolean) As Byte()

        Dim RectVisible As Rectangle = MdlBitMap.GetVisibleRectangle(ArrPixels, IntWidth, IntHeight)

        If RectVisible.IsEmpty = True Then
            Return MdlFormat.EncodeFrame(New Byte() {0}, 1, 1, 0, 0, ArrMysteryBytes, BlnShadow)
        End If

        Dim ArrCropped(RectVisible.Width * RectVisible.Height - 1) As Byte
        For IntRow As Integer = 0 To RectVisible.Height - 1
            Buffer.BlockCopy(ArrPixels, (RectVisible.Y + IntRow) * IntWidth + RectVisible.X, ArrCropped, IntRow * RectVisible.Width, RectVisible.Width)
        Next

        Return MdlFormat.EncodeFrame(ArrCropped, RectVisible.Width, RectVisible.Height, IntOffsetX - RectVisible.X, IntOffsetY - RectVisible.Y, ArrMysteryBytes, BlnShadow)

    End Function

    ''' <summary>
    ''' Moves the pixels which are the same in all frames to a background frame, if this makes the graphic smaller.
    ''' </summary>
    Private Sub CreateBackgroundFrame()

        ' The format of the background frame and the other frames should be the same
        If Me.Frames.Any(Function(f) f.IsShadowFormat) = True Then
            Exit Sub
        End If

        ' Only the area which is part of every frame can have common pixels
        Dim RectCommon As Rectangle = Me.Frames(0).GetVisibleArea(False)
        For Each ObjFrame As ClsFrame In Me.Frames
            RectCommon = Rectangle.Intersect(RectCommon, ObjFrame.GetVisibleArea(False))
        Next

        If RectCommon.Width = 0 Or RectCommon.Height = 0 Then
            Exit Sub
        End If

        Dim ArrCommon(RectCommon.Width * RectCommon.Height - 1) As Byte

        For IntFrame As Integer = 0 To Me.Frames.Count - 1

            Dim ObjFrame As ClsFrame = Me.Frames(IntFrame)
            Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(ObjFrame.CoreImageBytes)
            Dim IntWidth As Integer = MdlFormat.GetFrameSize(ObjFrame.CoreImageBytes).Width

            For IntPixel As Integer = 0 To ArrCommon.Length - 1
                Dim IntX As Integer = IntPixel Mod RectCommon.Width + RectCommon.X + ObjFrame.OffsetX
                Dim IntY As Integer = IntPixel \ RectCommon.Width + RectCommon.Y + ObjFrame.OffsetY
                Dim BytIndex As Byte = ArrPixels(IntY * IntWidth + IntX)
                If IntFrame = 0 Then
                    ArrCommon(IntPixel) = BytIndex
                ElseIf ArrCommon(IntPixel) <> BytIndex Then
                    ArrCommon(IntPixel) = 0
                End If
            Next

        Next

        If Array.TrueForAll(ArrCommon, Function(b) b = 0) = True Then
            Exit Sub
        End If

        Dim ArrBackground As Byte() = EncodeCropped(ArrCommon, RectCommon.Width, RectCommon.Height, -RectCommon.X, -RectCommon.Y, Me.Frames(0).MysteryBytes, False)
        Dim LstNewBytes As New Generic.List(Of Byte())
        For Each ObjFrame As ClsFrame In Me.Frames
            LstNewBytes.Add(CropFrame(ObjFrame, ArrCommon, RectCommon))
        Next

        ' The background frame needs 4 bytes for its length, and the graphic needs 9 bytes at the start
        If LstNewBytes.Sum(Function(b) b.Length) + ArrBackground.Length + 13 >= Me.Frames.Sum(Function(f) f.CoreImageBytes.Length) Then
            Exit Sub
        End If

        For IntFrame As Integer = 0 To Me.Frames.Count - 1
            ReplaceBytes(Me.Frames(IntFrame), LstNewBytes(IntFrame))
        Next

        Dim ObjBackgroundFrame As New ClsFrame(Me)
        ReplaceBytes(ObjBackgroundFrame, ArrBackground)
        Me.Frames.Add(ObjBackgroundFrame, False)
        Me.HasBackgroundFrame = 1

    End Sub

End Class

Option Explicit On

Imports System.ComponentModel
Imports System.IO

''' <summary>
''' Size of a PNG image, and the position in that image which matches offset (0, 0) of a frame.
''' </summary>
Public Class ClsCanvasLayout

    Public Width As Integer
    Public Height As Integer
    Public OriginX As Integer ' A frame with offset X is drawn at (OriginX - X)
    Public OriginY As Integer

End Class

''' <summary>
''' <para>ClsFrame is an object to handle a ZT1 Frame.</para>
''' <para>A frame is one still picture of view of an animation.</para>
''' </summary>
''' <remarks>
''' It contains some properties such as width, height, offset; as well as a series of drawing instructions.
''' In 2019, there are still two "mystery bytes" of which the function is still unknown.
''' It's assumed the purpose of all other bytes has been discovered.
''' The meaning of the bytes is documented in MdlFormat.
''' </remarks>
Public Class ClsFrame

    Implements INotifyPropertyChanged

    ' CoreImage means the actual frame's content. No background canvas, no grid, no 'extra frame'.
    ' The bitmap also implictly contains the width and height of this 'core' image.
    Private fr_CoreImageBitmap As ClsDirectBitmap = Nothing
    Private fr_CoreImageBytes As Byte() = New Byte() {} ' contains height/width and offsets after all.

    Private fr_OffsetX As Integer = 0
    Private fr_OffsetY As Integer = 0

    ' Not defaulted to New ClsGraphic(Nothing): the constructor below always overwrites this via
    ' Me.Parent = myParent, so a default-constructed value here was wasted on every single ClsFrame
    ' construction (each New ClsGraphic() also constructs its own New ClsPalette internally).
    Private fr_Parent As ClsGraphic = Nothing

    Private fr_MysteryBytes As Byte() = {1, 0} ' Always seems to be 01 00 in APE.

    Private fr_LastUpdated As String = Now.ToString("yyyyMMddHHmmss")                ' for caching purposes.



    ' === Regular

    ''' <summary>
    ''' New frame object has been created.
    ''' </summary>
    ''' <param name="myParent">ClsGraphic - the graphic (view) of which this frame is part</param>
    Public Sub New(myParent As ClsGraphic)

        ' Set parent
        Me.Parent = myParent

        ' 20170512 - consider automatically adding this frame to the parent's frame collection?

    End Sub

    ''' <summary>
    ''' Bytes for this ZT1 frame, as they are in a ZT1 Graphic file. Empty if there is no image yet.
    ''' </summary>
    ''' <returns>Byte()</returns>
    Public Property CoreImageBytes As Byte()
        Get
            Return fr_CoreImageBytes
        End Get
        Set(value As Byte())
            fr_CoreImageBytes = value
            NotifyPropertyChanged("CoreImageBytes")
        End Set
    End Property


    ''' <summary>
    ''' Image bitmap (if set)
    ''' </summary>
    ''' <returns>Bitmap</returns>
    Public Property CoreImageBitmap As ClsDirectBitmap
        ' What is the core image bitmap?
        Get
            Return fr_CoreImageBitmap
        End Get
        Set(value As ClsDirectBitmap)
            fr_CoreImageBitmap = value
            NotifyPropertyChanged("CoreImageBitmap")
        End Set
    End Property

    ''' <summary>
    ''' Parent graphic of this ZT1 frame
    ''' </summary>
    ''' <returns>ClsGraphic</returns>
    Public Property Parent As ClsGraphic
        ' What is the parent object (ClsGraphic) of our frame?
        ' Or in other words: which ZT1 Graphic does this frame belong to?
        Get
            Return fr_parent
        End Get
        Set(value As ClsGraphic)
            fr_parent = value
            NotifyPropertyChanged("Parent")
        End Set
    End Property

    ''' <summary>
    ''' Horizontal offset (X) of this frame.
    ''' How much should the image be moved to the left (+)/right (-), compared to the center of the square? (center is based on ZT1's cFootPrintX and cFootPrintY settings)
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property OffsetX As Integer
        Get
            Return fr_offsetX
        End Get
        Set(value As Integer)
            fr_offsetX = value
            NotifyPropertyChanged("OffsetX")
        End Set
    End Property

    ''' <summary>
    ''' Vertical offset (Y) of this frame.
    ''' How much should the image be moved to the top (+)/bottom (-), compared to the center of the square? (center is based on ZT1's cFootPrintX and cFootPrintY settings)
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property OffsetY As Integer
        Get
            Return fr_offsetY
        End Get
        Set(value As Integer)
            fr_offsetY = value
            NotifyPropertyChanged("OffsetY")
        End Set
    End Property

    ''' <summary>
    ''' Timestamp of last update. Used to see if re-rendering the frame is needed.
    ''' </summary>
    ''' <returns>Timestamp</returns>
    Public Property LastUpdated As String
        ' Used to see if re-rendering is needed.
        Get
            Return fr_lastUpdated
        End Get
        Set(value As String)
            fr_lastUpdated = value
            'NotifyPropertyChanged("LastUpdated") -> would cause a loop
        End Set
    End Property

    ''' <summary>
    ''' Whether this is the Marine Mania shadow format or not
    ''' </summary>
    ''' <returns>Boolean</returns>
    Public ReadOnly Property IsShadowFormat As Boolean
        Get
            Return MdlFormat.IsShadowFrame(Me.CoreImageBytes)
        End Get
    End Property

    ''' <summary>
    ''' <para>Mystery bytes is the term used in this project to refer to two bytes present in each frame.</para>
    ''' <para>Until now (16th of August 2019), the purpose of these 2 bytes is unknown. It's not been discovered yet if they have any purpose in the game.</para>
    ''' </summary>
    ''' <remarks>
    ''' Are they:
    ''' - another counter?
    ''' - another integrity check?
    ''' - a signature?
    ''' - some value used in the program used by Blue Fang/Rapan Animation Studio (Rapan LLC. Sofia) to create the graphics?
    ''' - ...
    '''
    ''' If anyone ever finds out, please let me know!
    ''' In the swinglog graphics (idle, used) (likely one of the earliest animations since the shadow is lacking), it's always 00 01
    ''' </remarks>
    ''' <returns>Byte()</returns>
    Public Property MysteryBytes As Byte()
        Get
            Return fr_MysteryBytes
        End Get
        Set(value As Byte())
            fr_MysteryBytes = value
            NotifyPropertyChanged("MysteryBytes")
        End Set
    End Property


    Public Event PropertyChanged(sender As Object, e As PropertyChangedEventArgs) Implements INotifyPropertyChanged.PropertyChanged

    ''' <summary>
    ''' This sub is used to inform the object that an important property has changed.
    ''' By calling this sub, the LastUpdated property will be set.
    ''' </summary>
    Private Sub NotifyPropertyChanged(ByVal StrSource As String)

        If IsNothing(Me.Parent) = False Then
            Me.LastUpdated = Me.Parent.LastUpdated
        End If

    End Sub

    ''' <summary>
    ''' <para>Returns the core bitmap image.</para>
    ''' <para>If the ZT1 Graphic has been rendered (CoreImageBitmap is set), it returns this cached version.</para>
    ''' <para>If the ZT1 Graphic hasn't been rendered yet, it renders the ZT1 Graphic from the bytes.</para>
    ''' </summary>
    ''' <returns>ClsDirectBitmap, or Nothing if this frame has no image yet. This is the cached version, so do not dispose it.</returns>
    Function GetCoreImageBitmap() As ClsDirectBitmap

        If IsNothing(Me.CoreImageBitmap) = True Then
            Me.RenderCoreImage()
        End If

        Return Me.CoreImageBitmap

    End Function

    ''' <summary>
    ''' <para>Renders the core image of this frame (without grid, offsets etc.) as a bitmap, based on the bytes (CoreImageBytes).</para>
    ''' <para>Warning: this method (re)sets the offsets and the mystery bytes for this frame!</para>
    ''' </summary>
    ''' <param name="LstWarnings">Receives things which are not right, but do not prevent showing the frame. May be Nothing.</param>
    ''' <exception cref="InvalidDataException">The frame is damaged, or uses colors which are not in the palette.</exception>
    Sub RenderCoreImage(Optional LstWarnings As Generic.List(Of String) = Nothing)

        If Me.CoreImageBytes.Length = 0 Then
            Me.CoreImageBitmap = Nothing
            Exit Sub
        End If

        Dim BmImage As ClsDirectBitmap = Me.RenderWithColors(Me.Parent.ColorPalette.Colors, LstWarnings)

        Me.OffsetY = MdlFormat.ReadInt16(Me.CoreImageBytes, 4)
        Me.OffsetX = MdlFormat.ReadInt16(Me.CoreImageBytes, 6)

        ' Entire ZT1 Graphic format is documented, EXCEPT for these 2 bytes.
        ' APE usually sets them to 00 00 (or was it 00 01? Needs verification).
        ' Anyhow, in ZT1 you will see that these mysterious bytes may vary.
        Me.MysteryBytes = {Me.CoreImageBytes(8), Me.CoreImageBytes(9)}

        Me.CoreImageBitmap = BmImage

    End Sub

    ''' <summary>
    ''' Renders this frame with any list of colors, without changing anything in this frame or its color palette.
    ''' </summary>
    ''' <param name="LstColors">Colors</param>
    ''' <param name="LstWarnings">Receives things which are not right, but do not prevent showing the frame. May be Nothing.</param>
    ''' <returns>ClsDirectBitmap</returns>
    Public Function RenderWithColors(LstColors As Generic.List(Of Color), Optional LstWarnings As Generic.List(Of String) = Nothing) As ClsDirectBitmap

        Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(Me.CoreImageBytes, LstWarnings)
        Dim ObjSize As Size = MdlFormat.GetFrameSize(Me.CoreImageBytes)

        ' This case is weird. It's for the Restaurant (objects/restrant/idle/NE).
        ' Some views contain 10 bytes: (00 00) (00 00) (00 00) (00 00) (D0 10)
        ' The idle view supposedly uses an extraFrame
        ' Which means no height/width, no offsets, and yet some weird mystery bytes.
        ' A bitmap can not be 0 x 0, so this is a work around.
        If ObjSize.Width = 0 Or ObjSize.Height = 0 Then
            Return New ClsDirectBitmap(1, 1)
        End If

        Dim ArrColors(255) As Integer
        Dim IntColors As Integer

        If Me.IsShadowFormat = True Then
            ' Marine Mania's underwater shadow format (compressed ZT1 Graphic)
            ' It does not rely on the palette.
            ArrColors(1) = Color.Black.ToArgb()
            IntColors = 2
        Else
            IntColors = Math.Min(256, LstColors.Count)
            For IntIndex As Integer = 1 To IntColors - 1
                ArrColors(IntIndex) = LstColors(IntIndex).ToArgb() Or &HFF000000
            Next
        End If

        Dim BmImage As New ClsDirectBitmap(ObjSize.Width, ObjSize.Height)
        Dim ArrBits As Integer() = BmImage.Bits

        For IntPixel As Integer = 0 To ArrPixels.Length - 1
            If ArrPixels(IntPixel) >= IntColors And ArrPixels(IntPixel) > 0 Then
                BmImage.Dispose()
                Throw New InvalidDataException("Row " & (IntPixel \ ObjSize.Width + 1) & " uses color " & ArrPixels(IntPixel) & ", but the color palette '" & Me.Parent.ColorPalette.FileName & "' only has " & IntColors & " colors.")
            End If
            ArrBits(IntPixel) = ArrColors(ArrPixels(IntPixel))
        Next

        Return BmImage

    End Function

    ''' <summary>
    ''' Returns the highest color index used in this frame.
    ''' </summary>
    Public Function GetHighestColorIndex() As Integer

        If Me.CoreImageBytes.Length = 0 Or Me.IsShadowFormat = True Then
            Return 0
        End If

        Dim IntHighest As Integer = 0
        For Each BytIndex As Byte In MdlFormat.DecodeFrame(Me.CoreImageBytes)
            If BytIndex > IntHighest Then
                IntHighest = BytIndex
            End If
        Next

        Return IntHighest

    End Function

    ''' <summary>
    ''' All frames which are visible in the image of this frame, from back to front.
    ''' </summary>
    ''' <param name="BlnBackground">Include the background graphic and the background frame, if enabled in the settings</param>
    Private Function GetLayers(BlnBackground As Boolean) As Generic.List(Of ClsFrame)

        Dim LstLayers As New Generic.List(Of ClsFrame)

        If BlnBackground = True Then

            ' Optional background ZT1 Graphic frame, e.g. animal + toy?
            If Cfg_Export_PNG_RenderBGZT1 = 1 AndAlso IsNothing(EditorBgGraphic) = False AndAlso EditorBgGraphic.Frames.Count > 0 Then
                LstLayers.Add(EditorBgGraphic.Frames(0))
            End If

            ' Draw 'extra' background frame, e.g. restaurants?
            If Cfg_Export_PNG_RenderBGFrame = 1 AndAlso Me.Parent.HasBackgroundFrame = 1 AndAlso Me.Parent.Frames.Count > 0 Then
                Dim ObjBackgroundFrame As ClsFrame = Me.Parent.Frames(Me.Parent.Frames.Count - 1)
                If ObjBackgroundFrame IsNot Me Then
                    LstLayers.Add(ObjBackgroundFrame)
                End If
            End If

        End If

        LstLayers.Add(Me)

        ' Frames without image have nothing to draw
        LstLayers.RemoveAll(Function(f) IsNothing(f.GetCoreImageBitmap()))
        Return LstLayers

    End Function

    ''' <summary>
    ''' <para>Returns a bitmap image for this frame.</para>
    ''' <para>If a background frame within this graphic exists, it will also be rendered if enabled. (for example: Restaurant)</para>
    ''' <para>If a background graphic has been set, it will also be rendered if enabled. (for example: Orang Utan toy)</para>
    ''' </summary>
    ''' <param name="BlnDrawGrid">Add grid. Defaults to false.</param>
    ''' <returns>ClsDirectBitmap. The center of the grid is in the center of the image. Dispose it if it's no longer needed.</returns>
    Function GetImage(Optional BlnDrawGrid As Boolean = False) As ClsDirectBitmap

        Dim LstLayers As Generic.List(Of ClsFrame) = Me.GetLayers(True)
        Dim BmGrid As ClsDirectBitmap = Nothing

        ' The canvas is by default 2 * Cfg_Grid_NumPixels, both in width and in height. It's larger if something would not fit.
        Dim IntHalfWidth As Integer = Cfg_Grid_NumPixels
        Dim IntHalfHeight As Integer = Cfg_Grid_NumPixels

        If BlnDrawGrid = True Then
            BmGrid = MdlBitMap.GetGrid(Cfg_Grid_FootPrintX, Cfg_Grid_FootPrintY)
            IntHalfWidth = Math.Max(IntHalfWidth, BmGrid.Width \ 2)
            IntHalfHeight = Math.Max(IntHalfHeight, BmGrid.Height \ 2)
        End If

        For Each ObjLayer As ClsFrame In LstLayers
            IntHalfWidth = Math.Max(IntHalfWidth, Math.Max(ObjLayer.OffsetX, ObjLayer.CoreImageBitmap.Width - ObjLayer.OffsetX) + 1)
            IntHalfHeight = Math.Max(IntHalfHeight, Math.Max(ObjLayer.OffsetY, ObjLayer.CoreImageBitmap.Height - ObjLayer.OffsetY) + 1)
        Next

        Dim BmOutput As New ClsDirectBitmap(IntHalfWidth * 2, IntHalfHeight * 2)

        If BlnDrawGrid = True Then
            MdlBitMap.DrawOnto(BmOutput, BmGrid, IntHalfWidth - BmGrid.Width \ 2, IntHalfHeight - BmGrid.Height \ 2)
        End If

        ' The center of the grid consists of 4 pixels. Offsets are relative to the bottom right one.
        For Each ObjLayer As ClsFrame In LstLayers
            MdlBitMap.DrawOnto(BmOutput, ObjLayer.CoreImageBitmap, IntHalfWidth + 1 - ObjLayer.OffsetX, IntHalfHeight + 1 - ObjLayer.OffsetY)
        Next

        Return BmOutput

    End Function

    ''' <summary>
    ''' Returns the area with pixels which are not transparent, relative to offset (0, 0).
    ''' </summary>
    ''' <param name="BlnBackground">Include the background graphic and the background frame, if enabled in the settings</param>
    ''' <returns>Rectangle. Empty if there are no visible pixels.</returns>
    Public Function GetVisibleArea(BlnBackground As Boolean) As Rectangle

        Dim RectArea As Rectangle = Rectangle.Empty

        For Each ObjLayer As ClsFrame In Me.GetLayers(BlnBackground)

            Dim RectLayer As Rectangle = MdlBitMap.GetVisibleRectangle(ObjLayer.CoreImageBitmap)

            If RectLayer.IsEmpty = False Then
                RectLayer.Offset(-ObjLayer.OffsetX, -ObjLayer.OffsetY)
                RectArea = If(RectArea.IsEmpty, RectLayer, Rectangle.Union(RectArea, RectLayer))
            End If

        Next

        Return RectArea

    End Function

    ''' <summary>
    ''' Determines the size of the PNG image for this frame, and where to draw in it.
    ''' </summary>
    Public Function GetExportLayout() As ClsCanvasLayout

        Dim ObjLayout As New ClsCanvasLayout

        ' 0 = canvas size
        ' 1 = relevant pixel area of graphic
        ' 2 = relevant pixel area of frame
        ' 3 = around the grid origin of frame

        Select Case Cfg_Export_PNG_CanvasSize

            Case 1, 2

                Dim RectArea As Rectangle = Rectangle.Empty

                If Cfg_Export_PNG_CanvasSize = 1 Then
                    For Each ObjFrame As ClsFrame In Me.Parent.Frames
                        Dim RectFrame As Rectangle = ObjFrame.GetVisibleArea(True)
                        If RectFrame.IsEmpty = False Then
                            RectArea = If(RectArea.IsEmpty, RectFrame, Rectangle.Union(RectArea, RectFrame))
                        End If
                    Next
                Else
                    RectArea = Me.GetVisibleArea(True)
                End If

                ' HENDRIX found out that completely transparent frames can cause issues.
                ' This is a simple fix: it seems that a 1x1 frame is valid in ZT1, even if it's transparent.
                ObjLayout.Width = Math.Max(1, RectArea.Width)
                ObjLayout.Height = Math.Max(1, RectArea.Height)
                ObjLayout.OriginX = -RectArea.X
                ObjLayout.OriginY = -RectArea.Y

            Case 3

                ' Convert everything relative to the center. Method contributed by HENDRIX.
                ' The idea is to generate a canvas around the center. By adding some spacing to the left/right or top/bottom,
                ' ZT Studio's import mechanisms will automatically apply the correct offsets again in ClsFrame::LoadPNG()
                ' There, the initial offset (before being corrected) is already determined by width /2 and height / 2
                ' Pick whatever is bigger: the part on the left or on the right of the center.
                Dim IntHalfWidth As Integer = 0
                Dim IntHalfHeight As Integer = 0

                For Each ObjLayer As ClsFrame In Me.GetLayers(True)
                    IntHalfWidth = Math.Max(IntHalfWidth, Math.Max(Math.Abs(ObjLayer.OffsetX), Math.Abs(ObjLayer.OffsetX - ObjLayer.CoreImageBitmap.Width)))
                    IntHalfHeight = Math.Max(IntHalfHeight, Math.Max(Math.Abs(ObjLayer.OffsetY), Math.Abs(ObjLayer.OffsetY - ObjLayer.CoreImageBitmap.Height)))
                Next

                ' Offsets are relative to the bottom right pixel of the center. Without the extra pixel, the last column and row would be lost.
                ObjLayout.Width = (IntHalfWidth + 1) * 2
                ObjLayout.Height = (IntHalfHeight + 1) * 2
                ObjLayout.OriginX = IntHalfWidth + 2
                ObjLayout.OriginY = IntHalfHeight + 2

            Case Else

                ObjLayout.Width = Cfg_Grid_NumPixels * 2
                ObjLayout.Height = Cfg_Grid_NumPixels * 2
                ObjLayout.OriginX = Cfg_Grid_NumPixels + 1
                ObjLayout.OriginY = Cfg_Grid_NumPixels + 1

        End Select

        Return ObjLayout

    End Function

    ''' <summary>
    ''' <para>Updates the offsets (moves the image) of this frame, or of all frames in the graphic.</para>
    ''' <para>Nothing changes if one of the frames would get an invalid offset.</para>
    ''' </summary>
    ''' <param name="PntCoordOffsetChanges">Point - how much to move. Positive = to the left/top.</param>
    ''' <param name="BlnBatchFix">Always move all frames, regardless of the settings</param>
    Public Sub UpdateOffsets(PntCoordOffsetChanges As Point, Optional BlnBatchFix As Boolean = False)

        Dim LstFrames As New Generic.List(Of ClsFrame)

        ' Either the entire graphic or just this frame
        If Cfg_Editor_RotFix_IndividualFrame <> 1 Or BlnBatchFix = True Then
            LstFrames.AddRange(Me.Parent.Frames)
        Else
            LstFrames.Add(Me)
        End If

        ' Frames without image have no offsets
        LstFrames.RemoveAll(Function(f) f.CoreImageBytes.Length = 0)

        For Each ObjFrame As ClsFrame In LstFrames
            If MdlFormat.IsValidOffset(ObjFrame.OffsetX + PntCoordOffsetChanges.X) = False Or MdlFormat.IsValidOffset(ObjFrame.OffsetY + PntCoordOffsetChanges.Y) = False Then
                Throw New InvalidOperationException("The offsets should be between " & Short.MinValue & " and " & Short.MaxValue & ". Nothing was changed.")
            End If
        Next

        For Each ObjFrame As ClsFrame In LstFrames
            ObjFrame.OffsetX += PntCoordOffsetChanges.X
            ObjFrame.OffsetY += PntCoordOffsetChanges.Y
            MdlFormat.WriteInt16(ObjFrame.CoreImageBytes, 4, ObjFrame.OffsetY)
            MdlFormat.WriteInt16(ObjFrame.CoreImageBytes, 6, ObjFrame.OffsetX)
        Next

    End Sub

    ''' <summary>
    ''' Moves frame to a different position
    ''' </summary>
    ''' <remarks>
    ''' No longer in use, but still kept just in case.
    ''' </remarks>
    ''' <param name="IntNewIndex">Integer</param>
    ''' <param name="ZtFrame">ClsFrame. Defaults to editorFrame</param>
    ''' <param name="ZtGraphic">ClsGraphic. Defaults to editorGraphic</param>
    Public Sub UpdateIndex(IntNewIndex As Integer, Optional ZtFrame As ClsFrame = Nothing, Optional ZtGraphic As ClsGraphic = Nothing)

        Try

            If IsNothing(ZtFrame) Then
                ZtFrame = EditorFrame
            End If

            If IsNothing(ZtGraphic) Then
                ZtGraphic = EditorGraphic
            End If

            ' Get current list, remove item, add to new
            ZtGraphic.Frames.Remove(ZtFrame)

            ' Add to wanted place
            ZtGraphic.Frames.Insert(IntNewIndex, ZtFrame)

        Catch ex As Exception
            MdlZTStudio.UnhandledError(Me.GetType().FullName, "UpdateIndex", ex, True)
        End Try

    End Sub

    ''' <summary>
    ''' Loads a .PNG file and converts it to the bytes of a ZT1 frame.
    ''' </summary>
    ''' <param name="StrFileName">File name of PNG to load</param>
    ''' <param name="ObjInfo">Details from when this PNG file was exported, or Nothing if unknown</param>
    Public Sub LoadPNG(StrFileName As String, Optional ObjInfo As ClsFrameInfo = Nothing)

        Dim ObjIndexed As ClsIndexedImage = MdlPng.ReadIndexed(StrFileName)
        Dim IntImageWidth As Integer
        Dim IntImageHeight As Integer
        Dim RectCrop As Rectangle
        Dim ArrPixels As Byte()
        Dim BlnShadow As Boolean = False

        If IsNothing(ObjIndexed) = False AndAlso Me.CanUseIndexes(ObjIndexed, IsNothing(ObjInfo) = False) = True Then

            ' The PNG file has the same color palette as the graphic. No need to look up colors.
            IntImageWidth = ObjIndexed.Width
            IntImageHeight = ObjIndexed.Height
            RectCrop = MdlBitMap.GetVisibleRectangle(ObjIndexed.Pixels, IntImageWidth, IntImageHeight)

            ReDim ArrPixels(RectCrop.Width * RectCrop.Height - 1)
            For IntRow As Integer = 0 To RectCrop.Height - 1
                Buffer.BlockCopy(ObjIndexed.Pixels, (RectCrop.Y + IntRow) * IntImageWidth + RectCrop.X, ArrPixels, IntRow * RectCrop.Width, RectCrop.Width)
            Next

        Else

            ' Prevent a file lock on .PNG files.
            ' If files are locked, the files can't be automatically deleted after batch conversion.
            Dim BmpDraw As ClsDirectBitmap
            Using BmpDrawTemp As Bitmap = Bitmap.FromFile(StrFileName)
                BmpDraw = New ClsDirectBitmap(BmpDrawTemp)
            End Using

            Using BmpDraw
                IntImageWidth = BmpDraw.Width
                IntImageHeight = BmpDraw.Height
                ArrPixels = Me.GetPixelIndexes(BmpDraw, RectCrop, BlnShadow)
            End Using

        End If

        ' The offsets.
        ' "Zoot" (program by MadScientist) *seemed* to handle it by setting the offset to half the height/width.
        ' That approach at least centers your image, but it might still not be desired.
        ' Following the same approach though, as it's impossible to know the correct/desired offsets at this point.
        ' If this PNG file was exported by ZT Studio, the position in the image might be known.
        Dim IntOriginX As Integer = (IntImageWidth + 1) \ 2 + 1
        Dim IntOriginY As Integer = (IntImageHeight + 1) \ 2 + 1

        If IsNothing(ObjInfo) = False Then
            If ObjInfo.Layout.Width = IntImageWidth And ObjInfo.Layout.Height = IntImageHeight Then
                IntOriginX = ObjInfo.Layout.OriginX
                IntOriginY = ObjInfo.Layout.OriginY
            Else
                MdlZTStudio.Log(ZTStudioLogLevel.Information, Me.GetType().FullName, "LoadPNG", "The size of '" & StrFileName & "' changed since it was exported. Assuming that the graphic is centered.")
            End If
            Me.MysteryBytes = ObjInfo.MysteryBytes
        End If

        If RectCrop.IsEmpty = True Then
            ' Nothing visible. A transparent frame of 1 x 1 pixels is valid in ZT1. Its position does not matter.
            Me.SetPixels(New Byte() {0}, 1, 1, 0, 0, False)
        Else
            ' By cropping to the relevant area, the offset (relative to the top left of the frame) changes too.
            Me.SetPixels(ArrPixels, RectCrop.Width, RectCrop.Height, IntOriginX - RectCrop.X, IntOriginY - RectCrop.Y, BlnShadow)
        End If

    End Sub

    ''' <summary>
    ''' Replaces the image of this frame
    ''' </summary>
    ''' <param name="ArrPixels">Color indexes, 0 = transparent</param>
    ''' <param name="IntWidth">Width</param>
    ''' <param name="IntHeight">Height</param>
    ''' <param name="IntOffsetX">Offset X</param>
    ''' <param name="IntOffsetY">Offset Y</param>
    ''' <param name="BlnShadow">Use the compressed shadow format</param>
    Public Sub SetPixels(ArrPixels As Byte(), IntWidth As Integer, IntHeight As Integer, IntOffsetX As Integer, IntOffsetY As Integer, BlnShadow As Boolean)

        Me.CoreImageBytes = MdlFormat.EncodeFrame(ArrPixels, IntWidth, IntHeight, IntOffsetX, IntOffsetY, Me.MysteryBytes, BlnShadow)
        Me.OffsetX = IntOffsetX
        Me.OffsetY = IntOffsetY

        ' Force re-rendering based on the bytes. This way, the preview always shows what will be saved.
        Me.CoreImageBitmap = Nothing

    End Sub

    ''' <summary>
    ''' Whether the color indexes of an indexed PNG file have the same meaning in this graphic.
    ''' </summary>
    ''' <param name="ObjIndexed">Image from the PNG file</param>
    ''' <param name="BlnAdoptColors">Use all colors of the PNG file if the graphic has no colors yet</param>
    Private Function CanUseIndexes(ObjIndexed As ClsIndexedImage, BlnAdoptColors As Boolean) As Boolean

        Dim ObjPalette As ClsPalette = Me.Parent.ColorPalette

        ' The first color should be the only transparent one
        For IntIndex As Integer = 0 To ObjIndexed.Colors.Length - 1
            If (Color.FromArgb(ObjIndexed.Colors(IntIndex)).A = 0) <> (IntIndex = 0) Then
                Return False
            End If
        Next

        If ObjPalette.Colors.Count = 0 Then

            If BlnAdoptColors = False Then
                Return False
            End If

            For Each IntArgb As Integer In ObjIndexed.Colors
                ObjPalette.Colors.Add(Color.FromArgb(IntArgb), False)
            Next
            ObjPalette.InvalidateColorIndexCache()
            Return True

        End If

        ' Each color which is used should be the same in both palettes
        Dim ArrUsed(255) As Boolean
        For Each BytIndex As Byte In ObjIndexed.Pixels
            ArrUsed(BytIndex) = True
        Next

        For IntIndex As Integer = 1 To ObjIndexed.Colors.Length - 1
            If ArrUsed(IntIndex) = True Then
                If IntIndex >= ObjPalette.Colors.Count OrElse (ObjPalette.Colors(IntIndex).ToArgb() And &HFFFFFF) <> (ObjIndexed.Colors(IntIndex) And &HFFFFFF) Then
                    Return False
                End If
            End If
        Next

        Return True

    End Function

    ''' <summary>
    ''' Looks up the color index of each pixel in the relevant part of an image. New colors are added to the color palette.
    ''' </summary>
    ''' <param name="BmImage">Image. Partly transparent pixels are changed.</param>
    ''' <param name="RectCrop">Receives the relevant part. Empty if nothing is visible.</param>
    ''' <param name="BlnShadow">Receives whether the shadow format should be used</param>
    ''' <returns>Color indexes of the pixels in the relevant part, 0 = transparent</returns>
    Private Function GetPixelIndexes(BmImage As ClsDirectBitmap, ByRef RectCrop As Rectangle, ByRef BlnShadow As Boolean) As Byte()

        Dim ObjPalette As ClsPalette = Me.Parent.ColorPalette
        Dim ArrBits As Integer() = BmImage.Bits
        Dim IntTopLeft As Integer = ArrBits(0)
        Dim BlnHasTransparency As Boolean = False

        ' ZT1 does not support partly transparent pixels
        For IntPixel As Integer = 0 To ArrBits.Length - 1
            If (ArrBits(IntPixel) >> 24 And &HFF) < 128 Then
                ArrBits(IntPixel) = 0
                BlnHasTransparency = True
            Else
                ArrBits(IntPixel) = ArrBits(IntPixel) Or &HFF000000
            End If
        Next

        If BlnHasTransparency = True Then
            RectCrop = MdlBitMap.GetVisibleRectangle(BmImage)
        Else
            ' Like APE and ZOOT: the top left pixel of the imported PNG determines the transparent color of the image.
            RectCrop = MdlBitMap.GetDefiningRectangle(BmImage)
        End If

        If ObjPalette.Colors.Count = 0 Then
            ' The top left pixel of the original image (not of the cropped version!) is the transparent color.
            ' Icons and plaques might have a relevant pixel there. If there's real transparency, there is no need to use that color.
            If BlnHasTransparency = False Or ArrBits(0) = 0 Then
                ObjPalette.Colors.Add(Color.FromArgb(IntTopLeft), False)
            Else
                ObjPalette.Colors.Add(Color.FromArgb(0, Cfg_Grid_BackGroundColor), False)
            End If
        End If

        Dim ArrPixels(RectCrop.Width * RectCrop.Height - 1) As Byte

        ' If the current image is a shadow and the new one can be one too, keep this format
        If Me.IsShadowFormat = True AndAlso BlnHasTransparency = True AndAlso Array.TrueForAll(ArrBits, Function(i) i = 0 Or i = &HFF000000) = True Then
            BlnShadow = True
        End If

        ' Neighboring pixels often have the same color
        Dim IntPreviousColor As Integer = 0
        Dim BytPreviousIndex As Byte = 0
        Dim IntTarget As Integer = 0

        For IntY As Integer = RectCrop.Top To RectCrop.Bottom - 1
            For IntSource As Integer = IntY * BmImage.Width + RectCrop.Left To IntY * BmImage.Width + RectCrop.Right - 1

                If ArrBits(IntSource) <> IntPreviousColor Then
                    IntPreviousColor = ArrBits(IntSource)
                    If BlnShadow = True Then
                        BytPreviousIndex = If(IntPreviousColor = 0, CByte(0), CByte(1))
                    Else
                        BytPreviousIndex = CByte(ObjPalette.GetColorIndex(IntPreviousColor, True, BlnHasTransparency = False))
                    End If
                End If

                ArrPixels(IntTarget) = BytPreviousIndex
                IntTarget += 1

            Next
        Next

        Return ArrPixels

    End Function

    ''' <summary>
    ''' Saves the frame of a ZT1 Graphic to a .PNG file
    ''' </summary>
    ''' <param name="StrFileName">Destination filename</param>
    ''' <param name="ObjLayout">Size of the image, if already determined by GetExportLayout()</param>
    Public Sub SavePNG(StrFileName As String, Optional ObjLayout As ClsCanvasLayout = Nothing)

        If IsNothing(ObjLayout) = True Then
            ObjLayout = Me.GetExportLayout()
        End If

        Dim LstLayers As Generic.List(Of ClsFrame) = Me.GetLayers(True)

        ' All layers need to have the same palette to use its indexes
        If Cfg_Export_PNG_Indexed = 1 AndAlso LstLayers.TrueForAll(Function(f) f.Parent Is Me.Parent And f.IsShadowFormat = Me.IsShadowFormat) = True Then
            Me.SaveIndexedPNG(StrFileName, ObjLayout, LstLayers)
            Exit Sub
        End If

        Using BmOutput As New ClsDirectBitmap(ObjLayout.Width, ObjLayout.Height)

            ' Use ZT Studio's main window background color (transparent) or export with an entirely transparent background (user's choice)
            If Cfg_Export_PNG_CanvasSize = 0 And Cfg_Export_PNG_TransparentBG = 0 Then
                Dim IntBackground As Integer = Cfg_Grid_BackGroundColor.ToArgb()
                For IntPixel As Integer = 0 To BmOutput.Bits.Length - 1
                    BmOutput.Bits(IntPixel) = IntBackground
                Next
            End If

            For Each ObjLayer As ClsFrame In LstLayers
                MdlBitMap.DrawOnto(BmOutput, ObjLayer.CoreImageBitmap, ObjLayout.OriginX - ObjLayer.OffsetX, ObjLayout.OriginY - ObjLayer.OffsetY)
            Next

            BmOutput.Bitmap.Save(StrFileName, System.Drawing.Imaging.ImageFormat.Png)

        End Using

    End Sub

    ''' <summary>
    ''' Saves the frame as a PNG file which keeps the color palette, and the index of each color in it.
    ''' </summary>
    Private Sub SaveIndexedPNG(StrFileName As String, ObjLayout As ClsCanvasLayout, LstLayers As Generic.List(Of ClsFrame))

        Dim ObjImage As New ClsIndexedImage With {.Width = ObjLayout.Width, .Height = ObjLayout.Height}
        ReDim ObjImage.Pixels(ObjLayout.Width * ObjLayout.Height - 1)

        If Me.IsShadowFormat = True Then
            ObjImage.Colors = {0, Color.Black.ToArgb()}
        Else
            ObjImage.Colors = Me.Parent.ColorPalette.Colors.Select(Function(c) c.ToArgb()).ToArray()
        End If

        For Each ObjLayer As ClsFrame In LstLayers

            Dim ArrPixels As Byte() = MdlFormat.DecodeFrame(ObjLayer.CoreImageBytes)
            Dim ObjSize As Size = MdlFormat.GetFrameSize(ObjLayer.CoreImageBytes)

            For IntPixel As Integer = 0 To ArrPixels.Length - 1
                If ArrPixels(IntPixel) <> 0 Then
                    Dim IntX As Integer = ObjLayout.OriginX - ObjLayer.OffsetX + IntPixel Mod ObjSize.Width
                    Dim IntY As Integer = ObjLayout.OriginY - ObjLayer.OffsetY + IntPixel \ ObjSize.Width
                    If IntX >= 0 And IntX < ObjLayout.Width And IntY >= 0 And IntY < ObjLayout.Height Then
                        ObjImage.Pixels(IntY * ObjLayout.Width + IntX) = ArrPixels(IntPixel)
                    End If
                End If
            Next

        Next

        MdlPng.WriteIndexed(StrFileName, ObjImage)

    End Sub

End Class

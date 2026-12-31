Imports System.IO

''' <summary>
''' ClsPalette is a class to process the ZT1 Color Palette (.pal file)
''' </summary>
Public Class ClsPalette

    ''' <summary>
    ''' Maximum number of colors a ZT1 Color Palette can hold, including the transparent color at
    ''' index 0 - so up to 255 usable colors per graphic. Named so this limit isn't repeated as a
    ''' bare literal at each of its call sites.
    ''' </summary>
    Public Const IntMaxPaletteColors As Integer = 256

    Dim Pal_FileName As String = vbNullString ' The filename
    Dim Pal_Colors As New List(Of System.Drawing.Color) ' The actual list of colors. Should be 256 maximum, with the first one signifying the color that will be considered 'transparent'.
    Dim Pal_Parent As ClsGraphic = Nothing ' The graphic which is owner of this palette (not always set!)
    Dim Pal_ColorIndexCache As New Dictionary(Of Integer, Integer) ' Maps an opaque color (ARGB) to its index in Pal_Colors. Does not contain index 0. Avoids a linear scan per lookup.
    Dim Pal_ClosestIndexCache As New Dictionary(Of Integer, Integer) ' Same, for colors which are not in a full palette: index of the closest color.
    Dim Pal_ColorIndexCacheCount As Integer = -1 ' The value of Pal_Colors.Count for which the caches were last built.
    Dim Pal_FileVersion As String = vbNullString ' Identifies the version of the file on disk which was last read or written.
    Dim Pal_HasAddedColors As Boolean = False ' Whether colors were added since the file was last read or written.
    Dim Pal_RecoloredColors As New Dictionary(Of Integer, System.Drawing.Color) ' Index and original color of the colors which were replaced by Recolor()

    ''' <summary>
    ''' Creates a new instance of this class. Sets the parent graphic.
    ''' </summary>
    ''' <param name="ObjParent">ClsGraphic or Nothing. The parent of this color palette.</param>
    Public Sub New(ObjParent As ClsGraphic)
        Pal_Parent = ObjParent
    End Sub

    ''' <summary>
    ''' Forces the color index cache used by GetColorIndex() to rebuild on its next call.
    ''' Needed after any change to Colors that does not change its Count (e.g. reordering
    ''' or replacing an existing entry in place), since the cache is otherwise only
    ''' invalidated by a Count mismatch.
    ''' </summary>
    Public Sub InvalidateColorIndexCache()
        Pal_ColorIndexCacheCount = -1
    End Sub

    ''' <summary>
    ''' Inserts a color at the given index. Prefer this over mutating Colors directly (e.g.
    ''' Colors.Insert(...)): the frames in the parent graphic (if any) refer to colors by their index,
    ''' so all indexes after the new color need to change too.
    ''' </summary>
    ''' <param name="IntIndex">Index to insert at. Index 0 is always the transparent color, so this should be at least 1 if there are colors.</param>
    ''' <param name="ObjColor">Color to insert.</param>
    Public Sub AddColorAt(IntIndex As Integer, ObjColor As System.Drawing.Color)

        If Me.Colors.Count >= IntMaxPaletteColors Then
            Throw New InvalidOperationException("The maximum of 255 (+1 transparent) colors has been reached.")
        End If
        If IntIndex > Me.Colors.Count Or (IntIndex < 1 And Me.Colors.Count > 0) Then
            Throw New ArgumentOutOfRangeException(NameOf(IntIndex), "A color can not be added at index " & IntIndex & ".")
        End If

        Me.Colors.Insert(IntIndex, ObjColor)
        Me.InvalidateColorIndexCache()
        Pal_RecoloredColors.Clear()

        Me.RemapFrames(Function(i) If(i >= IntIndex, i + 1, i))

    End Sub

    ''' <summary>
    ''' Replaces the color at the given index in place. Prefer this over Colors(IntIndex) = ...
    ''' directly - Count doesn't change on an in-place replace, so the color index cache would
    ''' otherwise silently go stale for the replaced color (see issue #61).
    ''' </summary>
    ''' <param name="IntIndex">Index of the color to replace.</param>
    ''' <param name="ObjColor">New color.</param>
    Public Sub ReplaceColorAt(IntIndex As Integer, ObjColor As System.Drawing.Color)
        Me.Colors(IntIndex) = ObjColor
        Pal_RecoloredColors.Remove(IntIndex)
        Me.InvalidateColorIndexCache()
        Me.ResetFrameBitmaps()
    End Sub

    ''' <summary>
    ''' Returns the colors of this palette, with some of them replaced. This palette does not change.
    ''' </summary>
    ''' <param name="IntStart">Index of the first color to replace</param>
    ''' <param name="LstColors">New colors. The first one is the transparent color, so it's ignored.</param>
    Public Function GetRecoloredColors(IntStart As Integer, LstColors As Generic.List(Of System.Drawing.Color)) As Generic.List(Of System.Drawing.Color)

        If IntStart < 1 Or LstColors.Count < 2 Or IntStart + LstColors.Count - 1 > Me.Colors.Count Then
            Throw New InvalidOperationException("These " & (LstColors.Count - 1) & " colors can not replace the colors starting from index " & IntStart & ". This palette has " & Me.Colors.Count & " colors.")
        End If

        Dim LstResult As New Generic.List(Of System.Drawing.Color)(Me.Colors)
        For IntColor As Integer = 1 To LstColors.Count - 1
            LstResult(IntStart + IntColor - 1) = LstColors(IntColor)
        Next
        Return LstResult

    End Function

    ''' <summary>
    ''' Replaces some colors, like the game does if the player chooses another color for a building. This can be undone by RestoreColors().
    ''' </summary>
    ''' <param name="IntStart">Index of the first color to replace</param>
    ''' <param name="LstColors">New colors. The first one is the transparent color, so it's ignored.</param>
    Public Sub Recolor(IntStart As Integer, LstColors As Generic.List(Of System.Drawing.Color))

        Dim LstNewColors As Generic.List(Of System.Drawing.Color) = Me.GetRecoloredColors(IntStart, LstColors)

        For IntIndex As Integer = IntStart To IntStart + LstColors.Count - 2
            If Pal_RecoloredColors.ContainsKey(IntIndex) = False Then
                Pal_RecoloredColors.Add(IntIndex, Me.Colors(IntIndex))
            End If
            Me.Colors(IntIndex) = LstNewColors(IntIndex)
        Next

        Me.InvalidateColorIndexCache()
        Me.ResetFrameBitmaps()

    End Sub

    ''' <summary>
    ''' Restores the colors which were replaced by Recolor()
    ''' </summary>
    ''' <returns>Boolean. False if there was nothing to restore.</returns>
    Public Function RestoreColors() As Boolean

        If Pal_RecoloredColors.Count = 0 Then
            Return False
        End If

        For Each ObjColor As KeyValuePair(Of Integer, System.Drawing.Color) In Pal_RecoloredColors
            Me.Colors(ObjColor.Key) = ObjColor.Value
        Next

        Pal_RecoloredColors.Clear()
        Me.InvalidateColorIndexCache()
        Me.ResetFrameBitmaps()
        Return True

    End Function

    ''' <summary>
    ''' Moves the color at IntIndexNow to IntIndexDest, and updates the color indexes in every
    ''' frame in the parent graphic (if any). The frames are not encoded again, so nothing else changes.
    ''' </summary>
    ''' <param name="IntIndexNow">Current index of the color to move.</param>
    ''' <param name="IntIndexDest">Index to move it to.</param>
    Public Sub MoveColorTo(IntIndexNow As Integer, IntIndexDest As Integer)

        If IntIndexNow < 1 Or IntIndexDest < 1 Or IntIndexNow >= Me.Colors.Count Or IntIndexDest >= Me.Colors.Count Then
            Throw New ArgumentOutOfRangeException(NameOf(IntIndexDest), "The color at index " & IntIndexNow & " can not be moved to index " & IntIndexDest & ". The transparent color always has index 0.")
        End If

        Dim ObjColorToMove As System.Drawing.Color = Me.Colors(IntIndexNow)
        Me.Colors.RemoveAt(IntIndexNow)
        Me.Colors.Insert(IntIndexDest, ObjColorToMove)
        Pal_RecoloredColors.Clear()

        Me.InvalidateColorIndexCache()

        Me.RemapFrames(Function(i)
                           If i = IntIndexNow Then
                               Return IntIndexDest
                           ElseIf i > IntIndexNow And i <= IntIndexDest Then
                               Return i - 1
                           ElseIf i < IntIndexNow And i >= IntIndexDest Then
                               Return i + 1
                           End If
                           Return i
                       End Function)

    End Sub

    ''' <summary>
    ''' Replaces all color indexes in the frames of the parent graphic. The images look the same, so they don't need to be rendered again.
    ''' </summary>
    ''' <param name="FnNewIndex">Returns the new index for an existing index</param>
    Private Sub RemapFrames(FnNewIndex As Func(Of Integer, Integer))

        If IsNothing(Me.Parent) = True Then
            Exit Sub
        End If

        Dim ArrNewIndexes(255) As Byte
        For IntIndex As Integer = 0 To 255
            ' There is no index 256. A frame can only refer to index 255 here if it was already wrong.
            ArrNewIndexes(IntIndex) = CByte(Math.Min(255, FnNewIndex(IntIndex)))
        Next

        For Each ObjFrame As ClsFrame In Me.Parent.Frames
            MdlFormat.RemapFrame(ObjFrame.CoreImageBytes, ArrNewIndexes)
        Next

    End Sub

    ''' <summary>
    ''' Makes sure the frames of the parent graphic (if any) are rendered again when they are needed, because a color changed.
    ''' </summary>
    Public Sub ResetFrameBitmaps()

        If IsNothing(Me.Parent) = False Then
            For Each ObjFrame As ClsFrame In Me.Parent.Frames
                ObjFrame.CoreImageBitmap = Nothing
            Next
        End If

    End Sub

    ''' <summary>
    ''' The parent of this graphic. A ClsGraphic or nothing.
    ''' </summary>
    ''' <returns>ClsGraphic or Nothing</returns>
    Public Property Parent As ClsGraphic
        Get
            Return Pal_Parent
        End Get
        Set(value As ClsGraphic)
            Pal_Parent = value
        End Set
    End Property

    ''' <summary>
    ''' Filename of this color palette
    ''' </summary>
    ''' <returns></returns>
    Public Property FileName As String
        Get
            Return Pal_FileName
        End Get
        Set(value As String)
            Pal_FileName = value
        End Set
    End Property

    ''' <summary>
    ''' The color palette. Maximum 256 colors in total, the first one being a color that will be rendered entirely transparent.
    ''' </summary>
    ''' <returns></returns>
    Public Property Colors As List(Of System.Drawing.Color)
        Get
            Return Pal_Colors
        End Get
        Set(value As List(Of System.Drawing.Color))
            Pal_Colors = value
        End Set
    End Property

    ''' <summary>
    ''' Whether colors were added by GetColorIndex(), which are not in the .pal file yet.
    ''' </summary>
    Public ReadOnly Property HasAddedColors As Boolean
        Get
            Return Pal_HasAddedColors
        End Get
    End Property

    ''' <summary>
    ''' Identifies the current version of a file, without reading it.
    ''' </summary>
    Private Shared Function GetFileVersion(StrFileName As String) As String
        Dim ObjFile As New FileInfo(StrFileName)
        Return If(ObjFile.Exists, ObjFile.LastWriteTimeUtc.Ticks & "/" & ObjFile.Length, vbNullString)
    End Function

    ''' <summary>
    ''' Whether the .pal file changed since it was last read or written by this object.
    ''' </summary>
    Public Function IsChangedOnDisk() As Boolean
        Return Me.FileName = vbNullString OrElse GetFileVersion(Me.FileName) <> Pal_FileVersion
    End Function

    ''' <summary>
    ''' Reads a ZT1 Color palette (.pal file).
    ''' </summary>
    ''' <param name="StrFileName">Optional source filename. If not specified, defaults to filename property if already set</param>
    ''' <exception cref="ZTStudioFileFormatException">The file is missing or damaged. The colors in this object did not change.</exception>
    Sub ReadPal(Optional StrFileName As String = vbNullString)

        If StrFileName = vbNullString Then
            StrFileName = Me.FileName
        End If

        If File.Exists(StrFileName) = False Then
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "ReadPal", New FileNotFoundException("Could not find the color palette '" & StrFileName & "'."))
        End If

        Dim StrFileVersion As String = GetFileVersion(StrFileName)
        Dim LstColors As List(Of System.Drawing.Color) = ParsePal(File.ReadAllBytes(StrFileName), StrFileName)

        Me.FileName = StrFileName
        Me.Colors = LstColors
        Pal_RecoloredColors.Clear()
        Me.InvalidateColorIndexCache()
        Pal_FileVersion = StrFileVersion
        Pal_HasAddedColors = False

    End Sub

    ''' <summary>
    ''' Converts the bytes of a .pal file to a list of colors.
    ''' </summary>
    ''' <param name="ArrBytes">Contents of the file</param>
    ''' <param name="StrFileName">File name, to mention in errors</param>
    Private Shared Function ParsePal(ArrBytes As Byte(), StrFileName As String) As List(Of System.Drawing.Color)

        ' The first 4 bytes tell how many colors there are. Next, there are 4 bytes for each color: red, green, blue, alpha.
        Dim IntColorsPresent As Integer = (ArrBytes.Length - 4) \ 4
        Dim IntColors As Integer = If(ArrBytes.Length < 4, 0, MdlFormat.ReadUInt16(ArrBytes, 0))

        If ArrBytes.Length < 4 OrElse IntColors > IntColorsPresent Then
            Throw New ZTStudioFileFormatException("ClsPalette", "ReadPal", New InvalidDataException("The color palette '" & StrFileName & "' is damaged: it should contain " & IntColors & " colors, but it only has " & Math.Max(0, IntColorsPresent) & "."))
        End If
        If IntColors > IntMaxPaletteColors Then
            Throw New ZTStudioFileFormatException("ClsPalette", "ReadPal", New InvalidDataException("The color palette '" & StrFileName & "' has " & IntColors & " colors, while the maximum is " & IntMaxPaletteColors & "."))
        End If
        If ArrBytes.Length <> 4 + IntColors * 4 Then
            MdlZTStudio.Log(ZTStudioLogLevel.Information, "ClsPalette", "ReadPal", "'" & StrFileName & "' has " & (ArrBytes.Length - 4 - IntColors * 4) & " extra bytes.")
        End If

        Dim LstColors As New List(Of System.Drawing.Color)

        ' The alpha byte is nearly always FF and is not used in the game.
        For IntPosition As Integer = 4 To IntColors * 4 Step 4
            LstColors.Add(System.Drawing.Color.FromArgb(ArrBytes(IntPosition + 3), ArrBytes(IntPosition), ArrBytes(IntPosition + 1), ArrBytes(IntPosition + 2)), False)
        Next

        Return LstColors

    End Function

    ''' <summary>
    ''' Fills a datagridview with all colors. Changes the row heading to match the color. Implements some performance-boosts.
    ''' </summary>
    ''' <param name="ObjDataGridView">The datagridview where colors should be shown in</param>
    Sub FillPaletteGrid(ObjDataGridView As DataGridView)

        ' Filling the grid is slow, and different views of an object often have the same colors.
        If ObjDataGridView.Rows.Count = Me.Colors.Count And Me.Colors.Count > 0 Then
            Dim BlnEqual As Boolean = True
            For IntIndex As Integer = 0 To Me.Colors.Count - 1
                If ObjDataGridView.Rows(IntIndex).DefaultCellStyle.BackColor.ToArgb() <> System.Drawing.Color.FromArgb(255, Me.Colors(IntIndex)).ToArgb() Then
                    BlnEqual = False
                    Exit For
                End If
            Next
            If BlnEqual = True Then
                Exit Sub
            End If
        End If

        MdlZTStudio.Trace(Me.GetType().FullName, "FillPaletteGrid", "Preparing to add all colors to datagridview")

        ' This is done to greatly improve the speed of drawing.
        ' Something weird is going on though. Later in this code, all colors will be processed
        ObjDataGridView.GetType.InvokeMember("DoubleBuffered", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance Or System.Reflection.BindingFlags.SetProperty, Nothing, ObjDataGridView, New Object() {True})

        ' Clear previous colors
        ' (this might be necessary if a palette was rendered previously in the same DataGridView)
        ObjDataGridView.Rows.Clear()

        ' In the past, the rows were created and added into an array. The benefit is that all rows could be added at once.
        ' However, it turned out the AddRange() method took 5-6 seconds; while adding it to the DataGridView right away takes only 2/3 secs
        Dim IntAutoNumber As Integer = 0 ' Using this for autonumbering. Alternative would have been .IndexOf , but this is quicker.

        ' Prevent visible updates in between.
        ObjDataGridView.Visible = False

        For Each ObjColor As System.Drawing.Color In Me.Colors

            Dim ObjRow As New DataGridViewRow
            With ObjRow

                ' The first color is actually transparent, but show it opaque in the DataGridView 
                .DefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(255, ObjColor)
                .DefaultCellStyle.SelectionBackColor = System.Drawing.Color.FromArgb(255, ObjColor)

                .CreateCells(ObjDataGridView)
                .HeaderCell.Value = IntAutoNumber.ToString("0")
                .Cells(0).Value = IntAutoNumber.ToString("X2")

            End With

            ObjDataGridView.Rows.Add(ObjRow)
            IntAutoNumber += 1

        Next

        ' Make the DataGridView visible again, everything has bene added.
        ObjDataGridView.Visible = True
        MdlZTStudio.Trace(Me.GetType().FullName, "FillPaletteGrid", "Added all colors to datagridview")

    End Sub

    ''' <summary>
    ''' Rebuilds the color index cache if the palette's color count has changed since it was last
    ''' built. Colors are iterated from index 1 forward, so a later duplicate overwrites an earlier
    ''' one in the cache (relied upon by e.g. restrant.pal, which lists one color twice).
    ''' The alpha value in the .pal file has no meaning, so it is ignored.
    ''' </summary>
    Private Sub EnsureColorIndexCache()

        If Pal_ColorIndexCacheCount <> Me.Colors.Count Then
            Pal_ColorIndexCache.Clear()
            Pal_ClosestIndexCache.Clear()
            For IntIndex As Integer = 1 To Me.Colors.Count - 1
                Pal_ColorIndexCache(GetOpaque(Me.Colors(IntIndex).ToArgb())) = IntIndex
            Next
            Pal_ColorIndexCacheCount = Me.Colors.Count
        End If

    End Sub

    Private Shared Function GetOpaque(IntArgb As Integer) As Integer
        Return IntArgb Or &HFF000000
    End Function

    ''' <summary>
    ''' Looks up a color's index in this palette with no side effects: unlike GetColorIndex(), it
    ''' never adds the color if missing and never shows a dialog/raises an error. Returns False if
    ''' the color isn't in the palette. Uses the same O(1) cache as GetColorIndex(), so this is safe
    ''' to call from a hot path (e.g. inspecting a color under the mouse cursor).
    ''' </summary>
    ''' <param name="ObjColor">Color to look up.</param>
    ''' <param name="IntIndex">Set to the color's index if found, or -1 if not found.</param>
    ''' <returns>True if the color was found in the palette.</returns>
    Public Function TryGetColorIndex(ObjColor As System.Drawing.Color, ByRef IntIndex As Integer) As Boolean

        EnsureColorIndexCache()

        Dim IntOpaque As Integer = GetOpaque(ObjColor.ToArgb())

        If Pal_ColorIndexCache.TryGetValue(IntOpaque, IntIndex) = True Then
            Return True
        ElseIf Me.Colors.Count > 0 AndAlso GetOpaque(Me.Colors(0).ToArgb()) = IntOpaque Then
            IntIndex = 0
            Return True
        End If

        IntIndex = -1
        Return False

    End Function

    ''' <summary>
    ''' Returns the index of a color within this palette.
    ''' </summary>
    ''' <param name="ObjColor">The color of which the index in this palette should be returned</param>
    ''' <param name="BlnAddToPalette">Add the color to the palette if it's not present</param>
    ''' <returns></returns>
    Public Function GetColorIndex(ObjColor As System.Drawing.Color, Optional BlnAddToPalette As Boolean = True) As Integer
        Return Me.GetColorIndex(ObjColor.ToArgb(), BlnAddToPalette, True)
    End Function

    ''' <summary>
    ''' Returns the index of a color within this palette.
    ''' </summary>
    ''' <param name="IntArgb">The color of which the index in this palette should be returned</param>
    ''' <param name="BlnAddToPalette">Add the color to the palette if it's not present</param>
    ''' <param name="BlnBackgroundIsTransparent">
    ''' Whether opaque pixels in the transparent color of this palette, or in ZT Studio's background color, are transparent.
    ''' This is needed for images without transparency. In images with transparency, those pixels are part of the picture.
    ''' </param>
    ''' <returns>Index. 0 = transparent</returns>
    Public Function GetColorIndex(IntArgb As Integer, BlnAddToPalette As Boolean, BlnBackgroundIsTransparent As Boolean) As Integer

        If Me.Colors.Count = 0 Then
            ' This is a new color palette with no colors defined yet.
            ' Define the first color (transparent color) in this palette.
            Me.Colors.Add(System.Drawing.Color.FromArgb(0, Cfg_Grid_BackGroundColor), False)
        End If

        EnsureColorIndexCache()

        ' Fully transparent
        If (IntArgb And &HFF000000) = 0 Then
            Return 0
        End If

        Dim IntOpaque As Integer = GetOpaque(IntArgb)
        Dim IntColorIndex As Integer

        ' restrant.pal has a color listed twice.
        ' The graphic seems to rely on the last index.
        If Pal_ColorIndexCache.TryGetValue(IntOpaque, IntColorIndex) = True Then
            Return IntColorIndex
        End If

        If BlnBackgroundIsTransparent = True AndAlso
            (IntOpaque = GetOpaque(Me.Colors(0).ToArgb()) OrElse IntOpaque = GetOpaque(Cfg_Grid_BackGroundColor.ToArgb())) Then
            Return 0
        End If

        ' The color was not found in this palette. Add it?
        ' The last colors may be reserved for colors which can be changed in the game.
        Dim IntLimit As Integer = IntMaxPaletteColors - Cfg_Palette_ReservedColors

        If Me.Colors.Count < IntLimit Then

            If BlnAddToPalette = False Then
                Return -1
            End If

            Me.Colors.Add(System.Drawing.Color.FromArgb(IntOpaque), False)
            IntColorIndex = Me.Colors.Count - 1

            ' Keep the cache up to date, rather than building it again for each new color
            Pal_ColorIndexCache(IntOpaque) = IntColorIndex
            Pal_ColorIndexCacheCount = Me.Colors.Count
            Pal_HasAddedColors = True
            Return IntColorIndex

        End If

        If Pal_ClosestIndexCache.TryGetValue(IntOpaque, IntColorIndex) = True Then
            Return IntColorIndex
        End If

        ' No decision made yet
        If Cfg_Palette_Quantization = 0 Then

            Dim StrDetails As String =
                "The color palette '" & Me.FileName & "' already contains the maximum of " & IntLimit & " colors" &
                If(Cfg_Palette_ReservedColors > 0, " (" & Cfg_Palette_ReservedColors & " are reserved)", "") & "."

            If MdlZTStudio.Confirm(StrDetails & vbCrLf & vbCrLf &
                "Color: " & System.Drawing.Color.FromArgb(IntOpaque).ToString() & vbCrLf &
                "Transparent color: " & Me.Colors(0).ToString() & vbCrLf &
                "Graphic: " & If(IsNothing(Me.Parent), "", Me.Parent.FileName) & vbCrLf & vbCrLf &
                "ZT Studio can pick the closest matching color used so far." & vbCrLf &
                "You can expect a degradation in graphic quality." & vbCrLf & vbCrLf &
                "Press [Yes] to do this for all colors until you close ZT Studio." & vbCrLf &
                "Press [No] to stop, and fix the images or the color palette first.", "Too many colors!") = False Then

                Throw New ZTStudioFileFormatException(Me.GetType().FullName, "GetColorIndex", New InvalidOperationException("Too many colors. " & StrDetails))

            End If

            Cfg_Palette_Quantization = 1
            MdlZTStudio.Log(ZTStudioLogLevel.Information, Me.GetType().FullName, "GetColorIndex", "User opted to use color quantization.")

        End If

        IntColorIndex = GetClosestColorIndex(IntOpaque, Math.Min(IntLimit, Me.Colors.Count))
        Pal_ClosestIndexCache(IntOpaque) = IntColorIndex
        Return IntColorIndex

    End Function

    ''' <summary>
    ''' Finds the color which looks the most like the given color. Does not return the transparent color.
    ''' </summary>
    ''' <param name="IntArgb">Color</param>
    ''' <param name="IntCount">Number of colors in the palette to consider</param>
    ''' <remarks>
    ''' The human eye is more sensitive to green, and the sensitivity to red and blue depends on the amount of red.
    ''' This weighted distance is known as "redmean". It is close to much more complex methods, and only needs whole numbers.
    ''' </remarks>
    Private Function GetClosestColorIndex(IntArgb As Integer, IntCount As Integer) As Integer

        Dim ObjColor As System.Drawing.Color = System.Drawing.Color.FromArgb(IntArgb)
        Dim IntBestIndex As Integer = -1
        Dim IntBestDistance As Integer = Integer.MaxValue

        For IntIndex As Integer = 1 To IntCount - 1

            Dim ObjColorInPalette As System.Drawing.Color = Me.Colors(IntIndex)
            Dim IntRed As Integer = CInt(ObjColor.R) - ObjColorInPalette.R
            Dim IntGreen As Integer = CInt(ObjColor.G) - ObjColorInPalette.G
            Dim IntBlue As Integer = CInt(ObjColor.B) - ObjColorInPalette.B
            Dim IntRedMean As Integer = (CInt(ObjColor.R) + ObjColorInPalette.R) \ 2

            Dim IntDistance As Integer = (512 + IntRedMean) * IntRed * IntRed + 1024 * IntGreen * IntGreen + (767 - IntRedMean) * IntBlue * IntBlue

            If IntDistance < IntBestDistance Then
                IntBestDistance = IntDistance
                IntBestIndex = IntIndex
            End If

        Next

        If IntBestIndex = -1 Then
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "GetColorIndex", New InvalidOperationException("The color palette '" & Me.FileName & "' has no usable colors."))
        End If

        Return IntBestIndex

    End Function

    ''' <summary>
    ''' Writes the color palette to the specified filename.
    ''' </summary>
    ''' <param name="StrFileName">Destination filename. Must be specified.</param>
    ''' <param name="BlnOverwrite">Overwrite the destination file.</param>
    ''' <exception cref="ZTStudioFileFormatException">The file could not be written. An existing file did not change.</exception>
    Public Sub WritePal(StrFileName As String, BlnOverwrite As Boolean)

        Try

            If BlnOverwrite = False AndAlso File.Exists(StrFileName) = True Then
                Throw New IOException("There is already a color palette '" & StrFileName & "'.")
            End If
            If Me.Colors.Count > IntMaxPaletteColors Then
                Throw New InvalidOperationException("The color palette has " & Me.Colors.Count & " colors, while the maximum is " & IntMaxPaletteColors & ".")
            End If

            Dim LstBytes As New Generic.List(Of Byte)(4 + Me.Colors.Count * 4)
            MdlFormat.AddInt32(LstBytes, Me.Colors.Count)

            For IntIndex As Integer = 0 To Me.Colors.Count - 1
                LstBytes.Add(Me.Colors(IntIndex).R)
                LstBytes.Add(Me.Colors(IntIndex).G)
                LstBytes.Add(Me.Colors(IntIndex).B)

                ' Only the first color is transparent (00), all others are opaque (FF)
                LstBytes.Add(If(IntIndex = 0, CByte(0), CByte(255)))
            Next

            MdlFormat.WriteFile(StrFileName, LstBytes.ToArray())

            Me.FileName = StrFileName
            Pal_FileVersion = GetFileVersion(StrFileName)
            Pal_HasAddedColors = False

        Catch ex As Exception
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "WritePal", ex)
        End Try

    End Sub


    ' === extra functions ===

    ''' <summary>
    ''' Unused function. Should be moved to a module instead.
    ''' Was originally intended for a feature where ZT Studio would automatically improve graphics, also by combining color palettes (shared palette)
    ''' </summary>
    ''' <param name="LstColorPalettes">List of ClsPalette objects to combine</param>
    ''' <returns>ObjColorPalette - a new color palette (combination of all the source palettes)</returns>
    Function CombineColorPalettes(LstColorPalettes As List(Of ClsPalette)) As ClsPalette

        ' This function should allow to create/combine color palettes.
        ' There needs to be a check if there aren't too many colors! 

        Debug.Print("Combine color palettes.")

        Dim ObjCombinedPalette As New ClsPalette(Nothing)

        ' for each color palette: check if color exists in the new palette.
        For Each ObjColorPalette As ClsPalette In LstColorPalettes
            For Each ObjColor As System.Drawing.Color In ObjColorPalette.Colors

                ' Add color if it's new
                ObjCombinedPalette.GetColorIndex(ObjColor, True)

            Next
        Next

        Return ObjCombinedPalette

    End Function

    ''' <summary>
    ''' Exports color palette to a .PNG file. Dimensions are 16x16, which leaves room for 256 colors. 
    ''' <para>Warning: overwrites file without asking</para>
    ''' </summary>
    ''' <remarks>
    ''' Recoloring is popular in ZT1 circles to create "new" animals, but they often relied on two main methods:
    ''' * recoloring each frame individually, then re-import it into APE
    ''' * recolor one frame which contains most colors used in the animal, then use this to replace the .pal file
    ''' 
    ''' The idea is that the .PNG can easily be colored with any third party graphic image manipulation program (such as GIMP, but also Paint.NET, PhotoShop etc.)
    ''' The entire palette of an existing animal can be recolored at once. And it can be reimported in a later step.
    ''' </remarks>
    ''' <param name="StrExportFileName">Destination file name</param>
    Sub ExportToPNG(StrExportFileName As String)

        Try

        ' Using instead of a manual Bmp.Dispose() at the end, so Bmp is reliably disposed even if
        ' Bmp.Save() throws (e.g. StrExportFileName's directory doesn't exist).
        Using Bmp As New Bitmap(16, 16)

            ' Perform Drawing here
            Dim IntX As Integer = 0 ' Will be used to process a bitmap from left to right
            Dim IntY As Integer = 0 ' Will be used to process a bitmap from top to bottom
            Dim IntColor As Integer

            MdlZTStudio.Trace(Me.GetType().FullName, "ExportToPNG", "Exporting color palette as .PNG to " & StrExportFileName)

            ' Todo: optimize SetPixel()
            ' For each row
            While IntY < 16

                ' for each col
                While IntX < 16 And IntColor < Me.Colors.Count

                    Bmp.SetPixel(IntX, IntY, Me.Colors(IntColor))
                    IntColor += 1
                    IntX += 1
                End While

                ' reset, next line
                IntX = 0
                IntY += 1

            End While


            If File.Exists(StrExportFileName) = True Then
                MdlZTStudio.Trace(Me.GetType().FullName, "ExportToPNG", "Overwriting existing file!")
                File.Delete(StrExportFileName)
            End If

            Bmp.Save(StrExportFileName, System.Drawing.Imaging.ImageFormat.Png)

        End Using

        MdlZTStudio.Trace(Me.GetType().FullName, "ExportToPNG", "Finished exporting color palette as .PNG")

        Catch ex As Exception
            MdlZTStudio.UnhandledError(Me.GetType().FullName, "ExportToPNG", ex, True, ZTStudioErrorCategory.FileFormat)
        End Try

    End Sub

    ''' <summary>
    ''' Imports color palette from a specially prepared .PNG file
    ''' </summary>
    ''' <remarks>See ExportToPNG()</remarks>
    ''' <param name="StrFileName">Source file name</param>
    Sub ImportFromPNG(StrFileName As String)

        Dim LstColors As New Generic.List(Of System.Drawing.Color)

        Using BmpSourceTemp As Bitmap = Bitmap.FromFile(StrFileName)
            Using BmpSource As New ClsDirectBitmap(BmpSourceTemp)
                ' Row by row
                For Each IntArgb As Integer In BmpSource.Bits
                    LstColors.Add(System.Drawing.Color.FromArgb(IntArgb))
                Next
            End Using
        End Using

        ' ExportToPNG() leaves the last pixels transparent if there are less than 256 colors
        While LstColors.Count > 1 AndAlso LstColors(LstColors.Count - 1).A = 0
            LstColors.RemoveAt(LstColors.Count - 1)
        End While

        Me.ImportColors(LstColors, StrFileName)

    End Sub

    ''' <summary>
    ''' Import colors from a GIMP Color Palette (.gpl)
    ''' </summary>
    ''' <remarks>
    ''' This is specifically developed due to the original author's preference for GIMP and since it's open source.
    ''' It is not intended to support other file formats at this point.
    ''' </remarks>
    ''' <param name="StrFileName">Source filename</param>
    Sub ImportFromGIMPPalette(StrFileName As String)

        ' Typical file contents of a .GPL file:

        ' GIMP Palette
        ' Name:   NameOfPaletteGoesHere
        ' Columns: 16
        ' #
        ' 0   1   0	#0
        ' <line for each color>
        ' 254 255 252	#254

        Dim LstColors As New Generic.List(Of System.Drawing.Color)

        ' The number of lines before the first color depends on the version of GIMP. Only lines with colors start with 3 numbers.
        For Each StrTextLine As String In File.ReadAllLines(StrFileName)

            Dim ObjMatch As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(StrTextLine, "^\s*(\d{1,3})\s+(\d{1,3})\s+(\d{1,3})(\s|$)")

            If ObjMatch.Success = True Then
                LstColors.Add(System.Drawing.Color.FromArgb(CInt(ObjMatch.Groups(1).Value), CInt(ObjMatch.Groups(2).Value), CInt(ObjMatch.Groups(3).Value)))
            End If

        Next

        Me.ImportColors(LstColors, StrFileName)

    End Sub

    ''' <summary>
    ''' Replaces all colors in this palette by the colors of another palette. Changes nothing if the new colors can not be used.
    ''' </summary>
    ''' <param name="LstSourceColors">New colors</param>
    ''' <param name="StrFileName">Source file name, to mention in errors</param>
    Private Sub ImportColors(LstSourceColors As Generic.List(Of System.Drawing.Color), StrFileName As String)

        Dim LstColors As New List(Of System.Drawing.Color)
        Dim SetSeenColors As New HashSet(Of Integer)

        For Each ObjColor As System.Drawing.Color In LstSourceColors

            ' Do not add duplicate colors, e.g. transparent stuff etc; UNLESS it's forced (= a user setting)
            ' Use case: After recoloring, some colors are suddenly identical (especially after they're made brighter or darker).
            ' Keep in mind that the graphics still refer to the original indexes of their colors.
            ' Adding duplicate colors in that case causes least problems.
            If SetSeenColors.Add(ObjColor.ToArgb()) = True Or Cfg_Palette_Import_PNG_Force_Add_Colors = 1 Then
                LstColors.Add(ObjColor, False)
            End If

        Next

        Dim StrProblem As String = vbNullString

        If LstColors.Count = 0 Then
            StrProblem = "it has no colors"
        ElseIf LstColors.Count > IntMaxPaletteColors Then
            StrProblem = "it has " & LstColors.Count & " colors, while the maximum is " & IntMaxPaletteColors
        ElseIf IsNothing(Me.Parent) = False Then

            Dim IntHighestIndex As Integer = 0
            For Each ObjFrame As ClsFrame In Me.Parent.Frames
                IntHighestIndex = Math.Max(IntHighestIndex, ObjFrame.GetHighestColorIndex())
            Next

            If IntHighestIndex >= LstColors.Count Then
                StrProblem = "it has " & LstColors.Count & " colors, but the graphic uses color " & IntHighestIndex & "." & vbCrLf &
                    "If some colors became identical after changing them, enable the setting to always add all colors"
            End If

        End If

        If StrProblem <> vbNullString Then
            Throw New ZTStudioFileFormatException(Me.GetType().FullName, "ImportColors", New InvalidDataException("The color palette '" & StrFileName & "' can not be used: " & StrProblem & "."))
        End If

        ' There's actually two possibilities here.
        ' Either regenerate the bytes for each frame in the parent graphic, since colors might have switched places.
        ' Or regenerate the image, since it might just be a recolor (relying on this option for now)
        Me.Colors = LstColors
        Pal_RecoloredColors.Clear()
        Me.InvalidateColorIndexCache()
        Me.ResetFrameBitmaps()

    End Sub

End Class

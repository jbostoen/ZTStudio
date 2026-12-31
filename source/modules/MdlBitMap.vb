''' <summary>
''' Contains functions related to bitmap operations
''' </summary>
Module MdlBitMap


    Private BmGridCache As ClsDirectBitmap = Nothing
    Private StrGridCacheKey As String = ""

    ''' <summary>
    ''' Draws an image on top of another one. Transparent pixels, and pixels outside of the destination, are not drawn.
    ''' </summary>
    ''' <param name="BmDestination">Image which will be changed</param>
    ''' <param name="BmSource">Image to draw</param>
    ''' <param name="IntX">Position of the left side in the destination</param>
    ''' <param name="IntY">Position of the top in the destination</param>
    Public Sub DrawOnto(BmDestination As ClsDirectBitmap, BmSource As ClsDirectBitmap, IntX As Integer, IntY As Integer)

        Dim ArrSource As Integer() = BmSource.Bits
        Dim ArrDestination As Integer() = BmDestination.Bits

        Dim IntFirstX As Integer = Math.Max(0, -IntX)
        Dim IntLastX As Integer = Math.Min(BmSource.Width, BmDestination.Width - IntX) - 1
        Dim IntFirstY As Integer = Math.Max(0, -IntY)
        Dim IntLastY As Integer = Math.Min(BmSource.Height, BmDestination.Height - IntY) - 1

        For IntRow As Integer = IntFirstY To IntLastY

            Dim IntSource As Integer = IntRow * BmSource.Width
            Dim IntDestination As Integer = (IntRow + IntY) * BmDestination.Width + IntX

            For IntColumn As Integer = IntFirstX To IntLastX
                If ArrSource(IntSource + IntColumn) <> 0 Then
                    ArrDestination(IntDestination + IntColumn) = ArrSource(IntSource + IntColumn)
                End If
            Next

        Next

    End Sub

    ''' <summary>
    ''' Returns the grid. It is only drawn again if the size or the color changed.
    ''' </summary>
    ''' <param name="IntFootPrintX">Sets the amount of squares (X)</param>
    ''' <param name="IntFootPrintY">Sets the amount of squares (Y)</param>
    ''' <returns>ClsDirectBitmap. Do not change or dispose it.</returns>
    Function GetGrid(IntFootPrintX As Integer, IntFootPrintY As Integer) As ClsDirectBitmap

        Dim StrKey As String = IntFootPrintX & "x" & IntFootPrintY & "/" & Cfg_Grid_ForeGroundColor.ToArgb()

        If StrKey <> StrGridCacheKey Then
            BmGridCache = DrawGridFootPrintXY(IntFootPrintX, IntFootPrintY)
            StrGridCacheKey = StrKey
        End If

        Return BmGridCache

    End Function

    ''' <summary>
    ''' Draws an isometric grid (squares).
    ''' </summary>
    ''' <param name="IntFootPrintX">Sets the amount of squares (X)</param>
    ''' <param name="IntFootPrintY">Sets the amount of squares (Y)</param>
    ''' <returns>Bitmap of a grid</returns>
    ''' <remarks>
    ''' Could be simplified: IntFootPrintX and IntFootPrintY are always simply the config parameters up till now.
    ''' However, for future use, do not change this.
    ''' </remarks>
    Function DrawGridFootPrintXY(IntFootPrintX As Integer, IntFootPrintY As Integer) As ClsDirectBitmap

        ' Draws a certain amount of squares.
        ' ZT1 uses either 1/4th of a square, or complete squares from there on. 
        ' Anything else doesn't seem to be too reliable!

        ' This function calculates where to put the center of the image.
        ' View:
        ' 0 = SE
        ' 1 = SW
        ' 2 = NE
        ' 3 = NW

        ' SE, cFootPrintX = 10, cFootPrintY = 8 ---> Front view of an object, 5 squares. Side: 4 squares.

        ' Draw bitmap with squares first.
        ' To do so, calculate the top left pixel of the center of the grid.
        Dim IntWidth As Integer = (IntFootPrintX + IntFootPrintY) * 16
        Dim IntHeight As Integer = IntWidth / 2

        ' Every grid square adds this much for X and Y - consider both directions to be efficient!
        Dim x_dim As Integer = IntFootPrintX * 16 + IntFootPrintY * 16
        Dim y_dim As Integer = IntFootPrintY * 8 + IntFootPrintX * 8
        Dim BmInput As New ClsDirectBitmap(x_dim * 2, y_dim * 2)

        ' Iirst point of the generated grid: intFootprintX * 32, +16px Y (center), 

        ' Find the center of the center of the generated grid bitmap.
        ' Next, align it with the center of the image.

        ' Starting info: coordinate, number of squares, even or odd (= extra row) 
        ' Keep track of how many squares are drawn
        ' Do not draw more squares than the max width

        Dim Coord As New Point((IntFootPrintX / 2) * 32, 0)

        ' Think with X=10,Y=8
        Dim IntCurFootPrintX As Integer
        Dim IntCurFootPrintY As Integer

        For IntCurFootPrintX = 2 To IntFootPrintX Step 2

            ' Starting point:
            Coord.X = x_dim - (IntWidth / 2) + (IntFootPrintX / 2 * 32)

            Coord.X = x_dim - (IntWidth / 2)  ' Move to the left
            Coord.X += ((IntFootPrintX - IntCurFootPrintX) / 2) * 32  ' What can we add?

            Coord.Y = y_dim - (IntHeight / 2) + 16 * (IntCurFootPrintX / 2)
            Coord.Y -= 16

            ' Draw the first square, which is easy.
            ' Footprints step by 2
            For IntCurFootPrintY = 2 To IntFootPrintY Step 2

                ' For each
                Coord.X += 32
                Coord.Y += 16

                MdlBitMap.DrawGridSquare(Coord, BmInput)

            Next

        Next

        Return BmInput

    End Function

    ''' <summary>
    ''' Draws a square (for a grid)
    ''' </summary>
    ''' <param name="ObjCoordTopLeft">The top left coordinate</param>
    ''' <param name="BmInput">The ClsDirectBitmap to drawn on. If not specified</param>
    ''' <returns>ClsDirectBitmap of a full square</returns>
    Function DrawGridSquare(ObjCoordTopLeft As Point, Optional BmInput As ClsDirectBitmap = Nothing) As ClsDirectBitmap

        ' Todo: replace SetPixel()?

        If IsNothing(BmInput) = True Then
            BmInput = New ClsDirectBitmap(Cfg_Grid_NumPixels * 2, Cfg_Grid_NumPixels * 2)
        End If

        Dim IntX As Integer
        Dim IntY As Integer = 0

        ' === Top left
        For IntX = -31 To 0

            BmInput.SetPixel(ObjCoordTopLeft.X + IntX, ObjCoordTopLeft.Y + IntY, Cfg_Grid_ForeGroundColor)

            ' Mirror to the right
            BmInput.SetPixel(ObjCoordTopLeft.X + 1 - IntX, ObjCoordTopLeft.Y + IntY, Cfg_Grid_ForeGroundColor)

            ' Mirror bottom part for bottom
            BmInput.SetPixel(ObjCoordTopLeft.X + IntX, ObjCoordTopLeft.Y - IntY + 1, Cfg_Grid_ForeGroundColor)
            BmInput.SetPixel(ObjCoordTopLeft.X + 1 - IntX, ObjCoordTopLeft.Y - IntY + 1, Cfg_Grid_ForeGroundColor)

            ' Width = 32; height = 16
            ' This means the height decreases slower
            If IntX Mod 2 = 0 Then
                IntY -= 1
            End If

        Next

        ' Center consists of 4px
        BmInput.SetPixel(ObjCoordTopLeft.X, ObjCoordTopLeft.Y, Cfg_Grid_ForeGroundColor)
        BmInput.SetPixel(ObjCoordTopLeft.X, ObjCoordTopLeft.Y + 1, Cfg_Grid_ForeGroundColor)
        BmInput.SetPixel(ObjCoordTopLeft.X + 1, ObjCoordTopLeft.Y, Cfg_Grid_ForeGroundColor)
        BmInput.SetPixel(ObjCoordTopLeft.X + 1, ObjCoordTopLeft.Y + 1, Cfg_Grid_ForeGroundColor)


        Return BmInput

    End Function



    ''' <summary>
    ''' Returns the smallest rectangle which contains all pixels that are not fully transparent
    ''' </summary>
    ''' <param name="BmInput">ClsDirectBitmap image</param>
    ''' <returns>Rectangle. Empty if there are no such pixels.</returns>
    Function GetVisibleRectangle(BmInput As ClsDirectBitmap) As Rectangle
        Return GetRectangleOfDifferences(BmInput.Bits, BmInput.Width, BmInput.Height, 0)
    End Function

    ''' <summary>
    ''' Returns the smallest rectangle which contains all pixels with a color index other than 0
    ''' </summary>
    Function GetVisibleRectangle(ArrPixels As Byte(), IntWidth As Integer, IntHeight As Integer) As Rectangle
        Return GetRectangleOfDifferences(ArrPixels, IntWidth, IntHeight, CByte(0))
    End Function

    ''' <summary>
    ''' Returns the defining rectangle for an image without transparency.
    ''' This means the rectangle which contains all pixels with a color that differs from the top left pixel.
    ''' </summary>
    ''' <param name="BmInput">ClsDirectBitmap image</param>
    ''' <returns>Rectangle. Empty if all pixels have the same color.</returns>
    Function GetDefiningRectangle(BmInput As ClsDirectBitmap) As Rectangle
        Return GetRectangleOfDifferences(BmInput.Bits, BmInput.Width, BmInput.Height, BmInput.Bits(0))
    End Function

    ''' <summary>
    ''' Returns the smallest rectangle which contains all values that differ from the given value.
    ''' Searches from each side, so pixels in the middle are mostly skipped.
    ''' </summary>
    Private Function GetRectangleOfDifferences(Of T As IEquatable(Of T))(ArrPixels As T(), IntWidth As Integer, IntHeight As Integer, ObjIgnoredValue As T) As Rectangle

        Dim IntFirst As Integer = 0
        While IntFirst < ArrPixels.Length AndAlso ArrPixels(IntFirst).Equals(ObjIgnoredValue) = True
            IntFirst += 1
        End While

        If IntFirst = ArrPixels.Length Then
            Return Rectangle.Empty
        End If

        Dim IntLast As Integer = ArrPixels.Length - 1
        While ArrPixels(IntLast).Equals(ObjIgnoredValue) = True
            IntLast -= 1
        End While

        Dim IntTop As Integer = IntFirst \ IntWidth
        Dim IntBottom As Integer = IntLast \ IntWidth
        Dim IntLeft As Integer = IntWidth
        Dim IntRight As Integer = -1

        For IntRow As Integer = IntTop To IntBottom

            Dim IntRowStart As Integer = IntRow * IntWidth

            For IntX As Integer = 0 To IntLeft - 1
                If ArrPixels(IntRowStart + IntX).Equals(ObjIgnoredValue) = False Then
                    IntLeft = IntX
                    Exit For
                End If
            Next

            For IntX As Integer = IntWidth - 1 To IntRight + 1 Step -1
                If ArrPixels(IntRowStart + IntX).Equals(ObjIgnoredValue) = False Then
                    IntRight = IntX
                    Exit For
                End If
            Next

        Next

        Return New Rectangle(IntLeft, IntTop, IntRight - IntLeft + 1, IntBottom - IntTop + 1)

    End Function

End Module

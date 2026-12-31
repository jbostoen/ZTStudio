''' <summary>
''' Shows the differences between the graphic in the main window and another graphic
''' </summary>
Public Class FrmCompare
    Inherits Form

    Private ReadOnly ObjOther As ClsGraphic
    Private ReadOnly TbFrame As New TrackBar With {.Dock = DockStyle.Bottom, .Minimum = 1, .LargeChange = 1}
    Private ReadOnly LblFrame As New Label With {.Dock = DockStyle.Bottom, .Height = 20, .TextAlign = ContentAlignment.MiddleCenter}
    Private ReadOnly ArrPictures As PictureBox() = {New PictureBox, New PictureBox, New PictureBox}
    Private ReadOnly ArrImages(2) As ClsDirectBitmap
    Private ObjComparison As ClsComparison

    ''' <summary>
    ''' New window
    ''' </summary>
    ''' <param name="ObjOther">Graphic to compare with</param>
    Public Sub New(ObjOther As ClsGraphic)

        Me.ObjOther = ObjOther
        Me.Text = "Compare graphics"
        Me.Font = New Font("Segoe UI", 8.25!)
        Me.ClientSize = New Size(1000, 640)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False

        Dim TxtSummary As New TextBox With {.Dock = DockStyle.Bottom, .Height = 150, .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Vertical, .BackColor = SystemColors.Window}
        Dim ObjTable As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 3, .RowCount = 2}
        Dim ArrTitles As String() = {"Main window: " & If(EditorGraphic.FileName, "(new graphic)"), "Compared with: " & ObjOther.FileName, "Differences"}

        ObjTable.RowStyles.Add(New RowStyle(SizeType.Absolute, 34))
        ObjTable.RowStyles.Add(New RowStyle(SizeType.Percent, 100))

        For IntColumn As Integer = 0 To 2
            ObjTable.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 33.3!))
            ObjTable.Controls.Add(New Label With {.Text = ArrTitles(IntColumn), .Dock = DockStyle.Fill}, IntColumn, 0)
            ArrPictures(IntColumn).Dock = DockStyle.Fill
            ArrPictures(IntColumn).SizeMode = PictureBoxSizeMode.CenterImage
            ArrPictures(IntColumn).BackColor = Cfg_Grid_BackGroundColor
            ObjTable.Controls.Add(ArrPictures(IntColumn), IntColumn, 1)
        Next

        Me.Controls.Add(ObjTable)
        Me.Controls.Add(LblFrame)
        Me.Controls.Add(TbFrame)
        Me.Controls.Add(TxtSummary)

        ObjComparison = MdlCompare.Compare(EditorGraphic, ObjOther)
        TxtSummary.Text = ObjComparison.GetSummary()
        TxtSummary.Select(0, 0)
        TbFrame.Maximum = Math.Max(1, ObjComparison.Frames.Count)
        AddHandler TbFrame.ValueChanged, Sub(sender As Object, e As EventArgs) Me.ShowFrame()

    End Sub

    Private Sub FrmCompare_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        ' Start with the first difference
        Dim ObjFrame As ClsFrameComparison = ObjComparison.Frames.Find(Function(f) f.DifferentPixels > 0)
        If IsNothing(ObjFrame) = False Then
            TbFrame.Value = ObjFrame.Number
        End If
        Me.ShowFrame()

    End Sub

    Private Sub FrmCompare_FormClosed(sender As Object, e As FormClosedEventArgs) Handles Me.FormClosed
        Me.SetImages(Nothing, Nothing, Nothing)
    End Sub

    Private Sub SetImages(BmFirst As ClsDirectBitmap, BmSecond As ClsDirectBitmap, BmDifferences As ClsDirectBitmap)

        Dim ArrNew As ClsDirectBitmap() = {BmFirst, BmSecond, BmDifferences}

        For IntImage As Integer = 0 To 2
            Dim BmPrevious As ClsDirectBitmap = ArrImages(IntImage)
            ArrImages(IntImage) = ArrNew(IntImage)
            ArrPictures(IntImage).Image = ArrNew(IntImage)?.Bitmap
            BmPrevious?.Dispose()
        Next

    End Sub

    Private Sub ShowFrame()

        Dim BmFirst As ClsDirectBitmap = MdlCompare.Render(EditorGraphic, TbFrame.Value - 1)
        Dim BmSecond As ClsDirectBitmap = MdlCompare.Render(ObjOther, TbFrame.Value - 1)
        Me.SetImages(BmFirst, BmSecond, MdlCompare.GetDifferences(BmFirst, BmSecond))

        If ObjComparison.Frames.Count >= TbFrame.Value Then
            LblFrame.Text = "Frame " & TbFrame.Value & ": " & ObjComparison.Frames(TbFrame.Value - 1).Details
        End If

    End Sub

End Class

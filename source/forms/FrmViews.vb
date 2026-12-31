Imports System.IO

''' <summary>
''' Shows all views in the folder of the current graphic side by side
''' </summary>
Public Class FrmViews
    Inherits Form

    ''' <summary>
    ''' One view, and how it's shown
    ''' </summary>
    Private Class ClsView

        Public Name As String
        Public Graphic As ClsGraphic
        Public Mirrored As Boolean = False
        Public Picture As PictureBox
        Public Images As ClsDirectBitmap() ' Rendered when they're needed

        ''' <summary>
        ''' Renders a frame. Offset (0, 0) is in the center.
        ''' </summary>
        Public Function GetImage(IntFrame As Integer) As ClsDirectBitmap

            IntFrame = IntFrame Mod Me.Images.Length

            If IsNothing(Me.Images(IntFrame)) = True Then

                Dim BmImage As ClsDirectBitmap = MdlCompare.Render(Me.Graphic, IntFrame)

                If Me.Mirrored = True Then
                    For IntRow As Integer = 0 To BmImage.Height - 1
                        Array.Reverse(BmImage.Bits, IntRow * BmImage.Width, BmImage.Width)
                    Next
                End If

                Me.Images(IntFrame) = BmImage

            End If

            Return Me.Images(IntFrame)

        End Function

    End Class

    Private ReadOnly StrFolder As String
    Private ReadOnly LstViews As New Generic.List(Of ClsView)
    Private ObjAniFile As ClsAniFile = Nothing
    Private RectArea As Rectangle ' The largest area of all views, relative to offset (0, 0)
    Private IntCurrentFrame As Integer = 0

    Private ReadOnly PnlViews As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoScroll = True, .BackColor = Cfg_Grid_BackGroundColor}
    Private ReadOnly ChkFootprint As New CheckBox With {.Text = "Footprint", .Checked = True, .AutoSize = True, .Margin = New Padding(3, 6, 3, 0)}
    Private ReadOnly ChkCenter As New CheckBox With {.Text = "Center", .Checked = True, .AutoSize = True, .Margin = New Padding(3, 6, 3, 0)}
    Private ReadOnly ChkAni As New CheckBox With {.Text = "Area of .ani file", .AutoSize = True, .Margin = New Padding(3, 6, 3, 0)}
    Private ReadOnly ChkMirrored As New CheckBox With {.Text = "Mirrored west views", .Checked = True, .AutoSize = True, .Margin = New Padding(3, 6, 3, 0)}
    Private ReadOnly ChkPlay As New CheckBox With {.Text = "Play animation", .AutoSize = True, .Margin = New Padding(3, 6, 3, 0)}
    Private ReadOnly CboZoom As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 70}
    Private ReadOnly LblInfo As New Label With {.Dock = DockStyle.Bottom, .Height = 36, .Padding = New Padding(5)}
    Private WithEvents TmrAnimation As New Timer

    Public Sub New()

        Me.Text = "All views"
        Me.Font = New Font("Segoe UI", 8.25!)
        Me.ClientSize = New Size(1100, 700)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False

        Dim PnlTop As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 34, .Padding = New Padding(3)}
        CboZoom.Items.AddRange({"50%", "100%", "200%", "300%", "400%"})
        CboZoom.SelectedIndex = 1
        PnlTop.Controls.AddRange({ChkFootprint, ChkCenter, ChkAni, ChkMirrored, ChkPlay, New Label With {.Text = "Zoom:", .AutoSize = True, .Margin = New Padding(12, 7, 0, 0)}, CboZoom})

        Me.Controls.Add(PnlViews)
        Me.Controls.Add(LblInfo)
        Me.Controls.Add(PnlTop)

        StrFolder = If(EditorGraphic.FileName = vbNullString, "", Path.GetDirectoryName(EditorGraphic.FileName))

        AddHandler ChkFootprint.CheckedChanged, Sub(sender As Object, e As EventArgs) Me.ArrangeViews()
        AddHandler ChkCenter.CheckedChanged, Sub(sender As Object, e As EventArgs) Me.RedrawViews()
        AddHandler ChkAni.CheckedChanged, Sub(sender As Object, e As EventArgs) Me.ArrangeViews()
        AddHandler ChkMirrored.CheckedChanged, Sub(sender As Object, e As EventArgs) Me.ArrangeViews()
        AddHandler CboZoom.SelectedIndexChanged, Sub(sender As Object, e As EventArgs) Me.ArrangeViews()
        AddHandler ChkPlay.CheckedChanged, Sub(sender As Object, e As EventArgs) TmrAnimation.Enabled = ChkPlay.Checked

    End Sub

    Private Sub FrmViews_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Dim LstProblems As New Generic.List(Of String)

        For Each StrName As String In Me.GetViewNames()

            Dim StrFileName As String = StrFolder & "\" & StrName
            Dim ObjGraphic As ClsGraphic

            If StrFileName.Equals(EditorGraphic.FileName, StringComparison.OrdinalIgnoreCase) = True OrElse StrFolder = "" Then
                ' Includes changes which are not saved yet
                ObjGraphic = EditorGraphic
            Else
                ObjGraphic = New ClsGraphic(Nothing)
                Try
                    ObjGraphic.Read(StrFileName)
                Catch ex As ZTStudioFileFormatException
                    LstProblems.Add(MdlZTStudio.GetReason(ex))
                    Continue For
                End Try
            End If

            Me.AddView(StrName, ObjGraphic, False)

        Next

        ' The game mirrors the east views of animals and guests to show the west views
        If LstViews.Count = 5 AndAlso {"N", "NE", "E", "SE", "S"}.All(Function(n) LstViews.Exists(Function(v) v.Name = n)) = True Then
            For Each ArrPair As String() In {New String() {"SW", "SE"}, New String() {"W", "E"}, New String() {"NW", "NE"}}
                Me.AddView(ArrPair(0), LstViews.Find(Function(v) v.Name = ArrPair(1)).Graphic, True)
            Next
        Else
            ChkMirrored.Checked = False
            ChkMirrored.Enabled = False
        End If

        ' All views have the same size on the screen
        RectArea = Rectangle.Empty
        For Each ObjView As ClsView In LstViews
            For Each ObjFrame As ClsFrame In ObjView.Graphic.Frames
                Dim RectFrame As Rectangle = ObjFrame.GetVisibleArea(False)
                If RectFrame.IsEmpty = False Then
                    ' Mirrored views need the same space on the other side
                    If ObjView.Mirrored = True Then
                        RectFrame.X = -RectFrame.Right
                    End If
                    RectArea = If(RectArea.IsEmpty, RectFrame, Rectangle.Union(RectArea, RectFrame))
                End If
            Next
        Next

        If StrFolder <> "" AndAlso File.Exists(ClsAniFile.GetFileName(StrFolder)) = True Then
            ObjAniFile = ClsAniFile.Read(ClsAniFile.GetFileName(StrFolder))
        Else
            ChkAni.Enabled = False
        End If

        LblInfo.Text = StrFolder & vbCrLf & String.Join(" ", LstProblems)
        TmrAnimation.Interval = Math.Max(15, EditorGraphic.AnimationSpeed)
        Me.ArrangeViews()

    End Sub

    ''' <summary>
    ''' Names of the views, in the order in which they turn around
    ''' </summary>
    Private Function GetViewNames() As IEnumerable(Of String)

        If StrFolder = "" Then
            Return {"(new graphic)"}
        End If

        Dim ArrOrder As String() = {"N", "NE", "E", "SE", "S", "SW", "W", "NW"}

        Return Directory.GetFiles(StrFolder).
            Where(Function(f) Path.GetExtension(f) = vbNullString AndAlso MdlFormat.IsGraphicFile(f) = True).
            Select(Function(f) Path.GetFileName(f).ToUpper()).
            OrderBy(Function(n) If(Array.IndexOf(ArrOrder, n) < 0, 99, Array.IndexOf(ArrOrder, n))).
            ThenBy(Function(n) n.PadLeft(8))

    End Function

    Private Sub AddView(StrName As String, ObjGraphic As ClsGraphic, BlnMirrored As Boolean)

        Dim ObjView As New ClsView With {.Name = StrName, .Graphic = ObjGraphic, .Mirrored = BlnMirrored, .Picture = New PictureBox}
        ReDim ObjView.Images(Math.Max(1, ObjGraphic.Frames.Count - ObjGraphic.HasBackgroundFrame) - 1)

        AddHandler ObjView.Picture.Paint, Sub(sender As Object, e As PaintEventArgs) Me.DrawView(ObjView, e.Graphics)
        LstViews.Add(ObjView)
        PnlViews.Controls.Add(ObjView.Picture)

    End Sub

    Private Function GetZoom() As Integer
        Return CInt(CboZoom.Text.TrimEnd("%"c))
    End Function

    ''' <summary>
    ''' The part which is visible for each view, relative to offset (0, 0)
    ''' </summary>
    Private Function GetVisiblePart() As Rectangle

        Dim RectPart As Rectangle = Rectangle.Union(RectArea, New Rectangle(-8, -8, 16, 16))

        If ChkFootprint.Checked = True Then
            Dim BmGrid As ClsDirectBitmap = MdlBitMap.GetGrid(Cfg_Grid_FootPrintX, Cfg_Grid_FootPrintY)
            Dim RectGrid As Rectangle = MdlBitMap.GetVisibleRectangle(BmGrid)
            RectGrid.Offset(-BmGrid.Width \ 2, -BmGrid.Height \ 2)
            RectPart = Rectangle.Union(RectPart, RectGrid)
        End If
        If ChkAni.Checked = True Then
            RectPart = Rectangle.Union(RectPart, Rectangle.FromLTRB(ObjAniFile.X0, ObjAniFile.Y0, ObjAniFile.X1, ObjAniFile.Y1))
        End If

        RectPart.Inflate(4, 4)
        Return RectPart

    End Function

    Private Sub ArrangeViews()

        Dim RectPart As Rectangle = Me.GetVisiblePart()

        PnlViews.SuspendLayout()
        For Each ObjView As ClsView In LstViews
            ObjView.Picture.Visible = (ObjView.Mirrored = False Or ChkMirrored.Checked = True)
            ObjView.Picture.Size = New Size(Math.Max(120, RectPart.Width * Me.GetZoom() \ 100), RectPart.Height * Me.GetZoom() \ 100 + 18)
        Next
        PnlViews.ResumeLayout()
        Me.RedrawViews()

    End Sub

    Private Sub RedrawViews()
        For Each ObjView As ClsView In LstViews
            ObjView.Picture.Invalidate()
        Next
    End Sub

    Private Sub DrawView(ObjView As ClsView, ObjGraphics As Drawing.Graphics)

        Dim RectPart As Rectangle = Me.GetVisiblePart()
        Dim IntZoom As Integer = Me.GetZoom()

        TextRenderer.DrawText(ObjGraphics, ObjView.Name & If(ObjView.Mirrored, " (mirrored)", "") & " - " & ObjView.Images.Length & " frames", Me.Font, New Point(2, 1), Cfg_Grid_ForeGroundColor)

        ' From here on, coordinates are relative to offset (0, 0)
        ObjGraphics.TranslateTransform(0, 18)
        ObjGraphics.ScaleTransform(IntZoom / 100.0F, IntZoom / 100.0F)
        ObjGraphics.TranslateTransform(-RectPart.X, -RectPart.Y)
        ObjGraphics.InterpolationMode = If(IntZoom < 100, Drawing2D.InterpolationMode.HighQualityBilinear, Drawing2D.InterpolationMode.NearestNeighbor)
        ObjGraphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half

        If ChkFootprint.Checked = True Then
            Dim BmGrid As ClsDirectBitmap = MdlBitMap.GetGrid(Cfg_Grid_FootPrintX, Cfg_Grid_FootPrintY)
            ' Same position as in the main window: the center of the grid consists of 4 pixels, and offset (0, 0) is the bottom right one
            ObjGraphics.DrawImage(BmGrid.Bitmap, New Rectangle(-BmGrid.Width \ 2 - 1, -BmGrid.Height \ 2 - 1, BmGrid.Width, BmGrid.Height))
        End If

        Dim BmImage As ClsDirectBitmap = ObjView.GetImage(IntCurrentFrame)
        ObjGraphics.DrawImage(BmImage.Bitmap, New Rectangle(-BmImage.Width \ 2, -BmImage.Height \ 2, BmImage.Width, BmImage.Height))

        If ChkAni.Checked = True Then
            Using ObjPen As New Pen(Color.Blue)
                ObjGraphics.DrawRectangle(ObjPen, ObjAniFile.X0, ObjAniFile.Y0, ObjAniFile.X1 - ObjAniFile.X0, ObjAniFile.Y1 - ObjAniFile.Y0)
            End Using
        End If

        If ChkCenter.Checked = True Then
            Using ObjPen As New Pen(Color.Red)
                ObjGraphics.DrawLine(ObjPen, -6, 0, 6, 0)
                ObjGraphics.DrawLine(ObjPen, 0, -6, 0, 6)
            End Using
        End If

    End Sub

    Private Sub TmrAnimation_Tick(sender As Object, e As EventArgs) Handles TmrAnimation.Tick
        IntCurrentFrame += 1
        Me.RedrawViews()
    End Sub

    Private Sub FrmViews_FormClosed(sender As Object, e As FormClosedEventArgs) Handles Me.FormClosed

        TmrAnimation.Dispose()
        For Each ObjView As ClsView In LstViews
            For Each BmImage As ClsDirectBitmap In ObjView.Images
                BmImage?.Dispose()
            Next
        Next

    End Sub

End Class

Imports System.IO

''' <summary>
''' Shows the current frame in all colors which the player can choose in the game
''' </summary>
Public Class FrmRecolor
    Inherits Form

    Private ReadOnly CboPalettes As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 110}
    Private ReadOnly NumIndex As New NumericUpDown With {.Width = 60, .Minimum = 1, .Maximum = 255}
    Private ReadOnly PnlPreviews As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoScroll = True, .BackColor = Cfg_Grid_BackGroundColor}
    Private ReadOnly LblInfo As New Label With {.Dock = DockStyle.Bottom, .Height = 40, .Padding = New Padding(5)}

    Public Sub New()

        Me.Text = "Preview replaceable colors"
        Me.Font = New Font("Segoe UI", 8.25!)
        Me.ClientSize = New Size(900, 620)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False

        Dim PnlTop As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 34, .Padding = New Padding(3)}
        Dim BtnRestore As New Button With {.Text = "Restore the original colors", .AutoSize = True}

        PnlTop.Controls.AddRange({
            New Label With {.Text = "Color palettes:", .AutoSize = True, .Margin = New Padding(3, 7, 3, 0)}, CboPalettes,
            New Label With {.Text = "First color to replace:", .AutoSize = True, .Margin = New Padding(15, 7, 3, 0)}, NumIndex,
            BtnRestore})
        CboPalettes.Items.AddRange({"8 colors", "16 colors"})

        Me.Controls.Add(PnlPreviews)
        Me.Controls.Add(LblInfo)
        Me.Controls.Add(PnlTop)

        AddHandler BtnRestore.Click,
            Sub(sender As Object, e As EventArgs)
                MdlColorPalette.RestoreColors()
                Me.UpdatePreviews()
            End Sub
        AddHandler CboPalettes.SelectedIndexChanged,
            Sub(sender As Object, e As EventArgs)
                NumIndex.Value = MdlColorPalette.GetDefaultRecolorIndex(If(CboPalettes.SelectedIndex = 0, 8, 16))
                Me.UpdatePreviews()
            End Sub
        AddHandler NumIndex.ValueChanged, Sub(sender As Object, e As EventArgs) Me.UpdatePreviews()

    End Sub

    Private Sub FrmRecolor_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        CboPalettes.SelectedIndex = 0
    End Sub

    Private Sub FrmRecolor_FormClosed(sender As Object, e As FormClosedEventArgs) Handles Me.FormClosed
        Me.ClearPreviews()
    End Sub

    Private Sub ClearPreviews()

        Dim ArrControls As Control() = PnlPreviews.Controls.Cast(Of Control)().ToArray()
        PnlPreviews.Controls.Clear()

        For Each ObjControl As Control In ArrControls
            DirectCast(ObjControl.Tag, IDisposable).Dispose()
            ObjControl.Dispose()
        Next

    End Sub

    ''' <summary>
    ''' Renders the frame with each color palette
    ''' </summary>
    Private Sub UpdatePreviews()

        Dim StrFolder As String = If(CboPalettes.SelectedIndex = 0, Cfg_Path_ColorPals8, Cfg_Path_ColorPals16)
        Dim IntFrame As Integer = EditorGraphic.Frames.IndexOf(EditorFrame)
        Dim IntStart As Integer = CInt(NumIndex.Value)

        Me.ClearPreviews()
        PnlPreviews.SuspendLayout()

        Try

            If Directory.Exists(StrFolder) = False Then
                Throw New DirectoryNotFoundException("The folder with color palettes does not exist: " & StrFolder)
            End If

            LblInfo.Text = "Click an image to see these colors in the main window. The color palette of the graphic only changes if it's saved." & vbCrLf &
                "The game replaces colors 248 to 255 (8 colors) and 232 to 247 (16 colors)."

            ' Only show the relevant part of the image. This is the same for all colors.
            Dim RectCrop As Rectangle = Rectangle.Empty

            For Each StrFileName As String In Directory.GetFiles(StrFolder, "*.pal")

                Dim ObjPalette As New ClsPalette(Nothing)
                ObjPalette.ReadPal(StrFileName)
                Dim LstColors As Generic.List(Of Color) = EditorGraphic.ColorPalette.GetRecoloredColors(IntStart, ObjPalette.Colors)

                Using BmFrame As ClsDirectBitmap = MdlCompare.Render(EditorGraphic, IntFrame, LstColors)

                    If RectCrop.IsEmpty = True Then
                        RectCrop = MdlBitMap.GetVisibleRectangle(BmFrame)
                        If RectCrop.IsEmpty = True Then
                            RectCrop = New Rectangle(0, 0, 1, 1)
                        End If
                    End If

                    Dim BmPreview As New ClsDirectBitmap(RectCrop.Width, RectCrop.Height)
                    MdlBitMap.DrawOnto(BmPreview, BmFrame, -RectCrop.X, -RectCrop.Y)

                    ' The label shows both the image and the name
                    Dim BtnPreview As New Button With {
                        .Image = BmPreview.Bitmap,
                        .Text = Path.GetFileNameWithoutExtension(StrFileName),
                        .TextImageRelation = TextImageRelation.ImageAboveText,
                        .Size = New Size(Math.Max(90, RectCrop.Width + 14), RectCrop.Height + 34),
                        .FlatStyle = FlatStyle.Flat,
                        .Tag = BmPreview
                    }
                    AddHandler BtnPreview.Click,
                        Sub(sender As Object, e As EventArgs)
                            EditorGraphic.ColorPalette.Recolor(IntStart, ObjPalette.Colors)
                            MdlColorPalette.UpdateMainWindow()
                        End Sub
                    PnlPreviews.Controls.Add(BtnPreview)

                End Using

            Next

        Catch ex As Exception When MdlZTStudio.IsExpected(ex)
            LblInfo.Text = MdlZTStudio.GetReason(ex)
        Finally
            PnlPreviews.ResumeLayout()
        End Try

    End Sub

End Class

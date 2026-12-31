
Imports System.IO


''' <summary>
''' Some methods related to color palettes
''' </summary>
Module MdlColorPalette

    ''' <summary>
    ''' Replaces color (specified by index) in the main color palette
    ''' </summary>
    ''' <param name="IntIndex">Index of color to be replaced</param>
    Sub ReplaceColor(IntIndex As Integer)

        If PickColor(FrmMain.DgvPaletteMain.Rows(IntIndex).DefaultCellStyle.BackColor) = False Then
            Exit Sub
        End If

        EditorGraphic.ColorPalette.ReplaceColorAt(IntIndex, FrmMain.DlgColor.Color)
        UpdateMainWindow()

    End Sub

    ''' <summary>
    ''' Lets the user pick a color. It's available in FrmMain.DlgColor.
    ''' </summary>
    ''' <param name="ObjColor">Color to start from</param>
    ''' <returns>Boolean. False if the user cancelled.</returns>
    Private Function PickColor(ObjColor As System.Drawing.Color) As Boolean

        With FrmMain.DlgColor
            .Color = ObjColor
            .AllowFullOpen = True
            .FullOpen = True
            .SolidColorOnly = True
            Return .ShowDialog() = DialogResult.OK
        End With

    End Function

    ''' <summary>
    ''' Shows the changed colors in the main window: both the color palette and the preview.
    ''' </summary>
    Public Sub UpdateMainWindow()
        EditorGraphic.ColorPalette.FillPaletteGrid(FrmMain.DgvPaletteMain)
        MdlZTStudioUI.UpdatePreview(True, True)
    End Sub

    ''' <summary>
    ''' Moves color in the palette to a new position.
    ''' This has repercussions: order of colors changes, hex values (color index) need to be updated!
    ''' </summary>
    ''' <param name="IntIndexNow">Current index</param>
    ''' <param name="IntIndexDest">Wanted index</param>
    Sub MoveColor(IntIndexNow As Integer, IntIndexDest As Integer)

        ' MoveColorTo() also updates the color indexes in each frame - see issue #61.
        EditorGraphic.ColorPalette.MoveColorTo(IntIndexNow, IntIndexDest)
        UpdateMainWindow()

    End Sub

    ''' <summary>
    ''' Adds a new color entry at the specified index. 
    ''' The color hasn't been picked yet, so by default it's transparent.
    ''' </summary>
    ''' <param name="IntIndexNow">Index</param>
    Sub AddColor(IntIndexNow As Integer)

        If EditorGraphic.ColorPalette.Colors.Count >= ClsPalette.IntMaxPaletteColors Then
            MdlZTStudio.HandledError("MdlColorPalette", "AddColor", "You can't add any more colors to this palette." & vbCrLf & "The maximum of 255 (+1 transparent) colors has been reached.")
            Exit Sub
        End If

        If PickColor(Cfg_Grid_BackGroundColor) = False Then
            Exit Sub
        End If

        ' Insert it at the position which was selected.
        EditorGraphic.ColorPalette.AddColorAt(IntIndexNow + 1, FrmMain.DlgColor.Color)
        UpdateMainWindow()

    End Sub

    ''' <summary>
    ''' Default index of the first replaceable color in the game
    ''' </summary>
    ''' <param name="IntColors">Number of colors, without the transparent one</param>
    ''' <returns>248 for 8 colors (e.g. the roof of the Restaurant), 232 for 16 colors, otherwise 1</returns>
    Public Function GetDefaultRecolorIndex(IntColors As Integer) As Integer
        Select Case IntColors
            Case 8 : Return 248
            Case 16 : Return 232
            Case Else : Return 1
        End Select
    End Function

    ''' <summary>
    ''' Restores the colors in the main window, after previewing replaceable colors
    ''' </summary>
    Public Sub RestoreColors()
        If EditorGraphic.ColorPalette.RestoreColors() = True Then
            UpdateMainWindow()
        End If
    End Sub

    ''' <summary>
    ''' Opens a color palette, displays it as a separate window.
    ''' </summary>
    ''' <param name="StrFileName">Source filename of the ZT1 color palette (.pal)</param>
    Sub LoadPalette(StrFileName As String)

        Try

            If File.Exists(StrFileName) Then

                If Path.GetExtension(StrFileName).ToLower() <> ".pal" Then
                    MdlZTStudio.HandledError("MdlColorPalette", "LoadPalette", "You did not select a ZT1 Color Palette (.pal file).")

                Else

                    ' Show a dedicated window
                    Dim CpPallete As New ClsPalette(Nothing)
                    Dim FrmColPal As New FrmPal

                    CpPallete.ReadPal(StrFileName)
                    CpPallete.FillPaletteGrid(FrmColPal.DgvPal)

                    FrmColPal.SsFileName.Text = Path.GetFileName(StrFileName)

                    FrmColPal.Show()

                End If

            Else
                MdlZTStudio.HandledError("MdlColorPalette", "LoadPalette", "Could not find '" & StrFileName & "'")
            End If

        Catch ex As Exception
            MdlZTStudio.HandledError("MdlColorPalette", "LoadPalette", "Could not open color palette '" & StrFileName & "'.", False, ex, ZTStudioErrorCategory.FileFormat)
        End Try

    End Sub
End Module

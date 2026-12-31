''' <summary>
''' Color Palette window
''' </summary>
Public Class FrmPal

    ''' <summary>
    ''' Handles color replacement in main color palette (in main window). 
    ''' This allows to quickly preview how graphics would look like too, with a different color pattern.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub BtnUseInMainPal_Click(sender As Object, e As EventArgs) Handles BtnUseInMainPal.Click

        ' If no main graphic has been loaded or created with at least 1 frame, there is nothing to replace.
        If EditorGraphic.ColorPalette.Colors.Count = 0 Then

            MdlZTStudio.HandledError(Me.GetType().FullName, "BtnUseInMainPal_Click", "You will need to open a ZT1 graphic file first before you can use this recolor feature.")
            Exit Sub

        End If

        ' The first color in both palettes is the transparent one
        Dim IntMaxColorIndex As Integer = EditorGraphic.ColorPalette.Colors.Count - Me.DgvPal.Rows.Count + 1
        Dim IntDefaultIndex As Integer = MdlColorPalette.GetDefaultRecolorIndex(Me.DgvPal.Rows.Count - 1)

        ' Can't be negative (main color palette color count is smaller than the count of this palette)
        If IntMaxColorIndex < 1 Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "BtnUseInMainPal_Click", "The color palette in the main window has less colors than this palette. Replacing is not possible.")
            Exit Sub
        End If

        Dim StrMessage As String = "" &
                "Index of first color to replace (can not be 0 since the transparent color is ignored)." & vbCrLf & vbCrLf &
                "For example, the index for the Restaurant would be 248 (roof 8 colors) or 232 (other roof 16 colors)" & vbCrLf & vbCrLf &
                "With the current palette, the index to start from should be between 1 and " & IntMaxColorIndex

        Dim strInput As String = InputBox(StrMessage, "Index of the first color to replace", If(IntDefaultIndex <= IntMaxColorIndex, IntDefaultIndex, 1).ToString())

        If strInput = vbNullString Then
            Exit Sub 'user pressed cancel
        End If

        Dim IntStart As Integer
        If Integer.TryParse(strInput, IntStart) = False OrElse IntStart < 1 OrElse IntStart > IntMaxColorIndex Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "BtnUseInMainPal_Click", "You need to specify a positive number, at least 1 and maximum " & IntMaxColorIndex & ".")
            Exit Sub
        End If

        ' Careful: the game uses color palettes consisting of 1 transparent color; followed by 8 or 16 shades of a color for color customization.
        ' The transparent color is ignored, it doesn't matter.
        Dim LstColors As New Generic.List(Of Color)
        For Each ObjDataRow As DataGridViewRow In DgvPal.Rows
            LstColors.Add(ObjDataRow.DefaultCellStyle.BackColor)
        Next

        EditorGraphic.ColorPalette.Recolor(IntStart, LstColors)
        MdlColorPalette.UpdateMainWindow()

    End Sub

    ''' <summary>
    ''' Handles restoring the colors which were replaced
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub BtnRestore_Click(sender As Object, e As EventArgs) Handles BtnRestore.Click
        MdlColorPalette.RestoreColors()
    End Sub

End Class

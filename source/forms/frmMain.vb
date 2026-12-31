Option Explicit On

Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>
''' Main user interface
''' </summary>
Public Class FrmMain

    ''' <summary>
    ''' Sets some info on loading
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Try

            ' Done to increase performance of adding colors to this palette.
            DgvPaletteMain.GetType.InvokeMember("DoubleBuffered", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance Or System.Reflection.BindingFlags.SetProperty, Nothing, DgvPaletteMain, New Object() {True})

            ' Always start with a new ZT1 Graphic with one frame
            EditorFrame = New ClsFrame(EditorGraphic)
            EditorGraphic.Frames.Add(EditorFrame)

            ' Background color derived from settings (based on previously configured settings)
            PicBox.BackColor = Cfg_grid_BackGroundColor

            ' Set grid size (based on previously configured settings)
            TsbFrame_fpX.Text = CStr(Cfg_grid_footPrintX)
            TsbFrame_fpY.Text = CStr(Cfg_grid_footPrintY)
            TsbFrame_OffsetAll.Checked = (Cfg_editor_rotFix_individualFrame = 1)

            ' ZT1 Default color palettes
            Me.UpdatePaletteMenus()
            Me.CreateToolsMenu()

            ' Shows the grid
            MdlZTStudioUI.UpdatePreview(True, True, 0)

            ' Update Explorer Panel to show folder structure of root folder
            MdlZTStudioUI.UpdateExplorerPane()

            ' If exists, load ZT1 Graphic. Won't decrease performance a lot and might be helpful while working on a project
            If File.Exists(Cfg_path_recentZT1) = True Then
                MdlZTStudioUI.LoadGraphic(Cfg_path_recentZT1)
            End If

        Catch ex As Exception
            ' The main form failed to initialize (e.g. a configured color palette folder is missing).
            ' Without this, the exception would only be caught by the application-wide safety net in
            ' ApplicationEvents.vb, which cannot attribute it to this specific method.
            MdlZTStudio.UnhandledError(Me.GetType().FullName, "Form1_Load", ex, True)
        End Try

    End Sub

    ''' <summary>
    ''' If "play animation" has been checked, the timer updates the preview. Timer interval = graphic animation speed.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TmrAnimation_Tick(sender As Object, e As EventArgs) Handles TmrAnimation.Tick

        ' Reset if maximum value has already been reached. Else, show next frame.
        ' The slider updates the preview.
        If TbFrames.Maximum > 1 Then
            TbFrames.Value = If(TbFrames.Value = TbFrames.Maximum, 1, TbFrames.Value + 1)
        End If

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to change background color
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbCanvasBG_Click(sender As Object, e As EventArgs) Handles TsbCanvasBG.Click

        With DlgColor
            .Color = Cfg_Grid_BackGroundColor

            If .ShowDialog() <> DialogResult.OK Then
                Exit Sub
            End If

            ' Remember this color
            Cfg_Grid_BackGroundColor = .Color

        End With

        ' Save this change
        MdlConfig.Write()

        ' Update UI in preview
        MdlZTStudioUI.UpdatePreview(False, True)

    End Sub

    ''' <summary>
    ''' Safely determines the folder to default a file dialog's InitialDirectory to, based on a
    ''' recently-used file path. New FileInfo(...) throws ArgumentException when StrRecentPath is
    ''' empty or otherwise invalid (e.g. nothing opened yet this session) - this catches that and
    ''' falls back to Cfg_Path_Root instead of letting the exception propagate out of a dialog's
    ''' Click/MouseDown handler.
    ''' </summary>
    ''' <param name="StrRecentPath">A recently used file path, possibly empty/invalid.</param>
    Private Function GetInitialDirectory(StrRecentPath As String) As String

        If Directory.Exists(StrRecentPath) = True Then
            Return StrRecentPath
        End If

        Try
            Dim StrDirectory As String = New FileInfo(StrRecentPath).Directory.FullName
            If StrDirectory <> vbNullString AndAlso Directory.Exists(StrDirectory) = True Then
                Return StrDirectory
            End If
        Catch ex As Exception
            ' Fall through to Cfg_Path_Root below.
        End Try

        Return Cfg_Path_Root

    End Function

    ''' <summary>
    ''' Handles toolbar button click to open ZT1 Graphic
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbZT1Open_Click(sender As Object, e As EventArgs) Handles TsbZT1Open.Click

        Try

            MdlZTStudio.Trace(Me.GetType().FullName, "TsbZT1Open_Click", "Open ZT1 file dialog.")
            MdlZTStudio.Trace(Me.GetType().FullName, "TsbZT1Open_Click", "Last used file: " & Cfg_Path_RecentZT1)

            ' Show dialog to open a ZT1 Graphic
            With DlgOpen
                .Title = "Pick a ZT1 Graphic"
                .DefaultExt = ""
                .Filter = "All files|*.*"

                .FileName = ""
                .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

                ' User did NOT cancel
                If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                    ' Load ZT1 Graphic
                    MdlZTStudioUI.LoadGraphic(DlgOpen.FileName)

                End If

            End With

        Catch ex As Exception
            MdlZTStudio.HandledError(Me.GetType().FullName, "TsbZT1Open_Click", "Could not open the ZT1 Graphic.", False, ex)
        End Try

    End Sub

    ''' <summary>
    ''' Handles value change of trackbar (slider) and updates preview accordingly
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TbFrames_ValueChanged(sender As Object, e As EventArgs) Handles TbFrames.ValueChanged

        ' The preview is already being updated
        If MdlZTStudioUI.BlnUpdatingSlider = True Then
            Exit Sub
        End If

        ' Buttons don't need to be updated for each step of an animation
        MdlZTStudioUI.UpdatePreview(True, Not TmrAnimation.Enabled, TbFrames.Value - 1)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to show about info (credits, version info)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbAbout_Click(sender As Object, e As EventArgs) Handles TsbAbout.Click

        Dim StrMessage As String =
            "About " & Application.ProductName & " " & Application.ProductVersion & vbCrLf &
            Strings.StrDup(50, "_") & vbCrLf &
            "© since 2015 by Jeffrey Bostoen" & vbCrLf &
            Cfg_GitHub_URL & vbCrLf &
            vbCrLf & vbCrLf &
            "" &
            "Bugs? " & vbCrLf &
            Strings.StrDup(25, "-") & vbCrLf &
            "- You can report them at GitHub. " & vbCrLf &
            "- Support not guaranteed. " & vbCrLf &
            "- Include the graphic files which are causing the problem. " & vbCrLf & vbCrLf &
            "" &
            "Credits? " & vbCrLf &
            Strings.StrDup(25, "-") & vbCrLf &
            "- Blue Fang for creating Zoo Tycoon 1 (and maybe the graphic format)." & vbCrLf &
            "- Microsoft for publishing the game." & vbCrLf &
            "- Rapan Studios for the animal designs." & vbCrLf &
            "- MadScientist and Jay for explaining the file format." & vbCrLf &
            "- Vondell for providing new PNG graphics to experiment with." & vbCrLf &
            "- HENDRIX for some contributions to the source code."

        MdlZTStudio.InfoBox(Me.GetType().FullName, "TsbAbout_Click", StrMessage)



    End Sub

    ''' <summary>
    ''' Handles toolbar button click to export frame as PNG
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_ExportPNG_Click(sender As Object, e As EventArgs) Handles TsbFrame_ExportPNG.Click

        ' Show save dialog
        With DlgSave
            .Title = "Save current frame as .PNG"
            .DefaultExt = ".png"
            .AddExtension = True
            .Filter = "PNG files (*.png)|*.png|All files|*.*"

            ' Suggest path based on most recently saved PNG
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentPNG)

            ' User did not cancel? Then save.
            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                ' Save current frame as PNG
                EditorFrame.SavePNG(DlgSave.FileName)

                ' Remember most recent PNG path
                Cfg_Path_RecentPNG = New System.IO.FileInfo(DlgSave.FileName).Directory.FullName
                MdlConfig.Write()

            End If

        End With


    End Sub


    ''' <summary>
    ''' Handles toolbar button click to open ZT1 Color palette (.pal file)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbZT1_OpenPal_Click(sender As Object, e As EventArgs) Handles TsbZT1_OpenPal.Click

        With DlgOpen

            .Title = "Pick a ZT1 Color Palette"
            .DefaultExt = ".pal"
            .Filter = "ZT1 Color Palette files (*.pal)|*.pal|All files|*.*"

            ' Set directory by default to where a ZT1 Graphic was last opened
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            ' If the user didn't press cancel, load palette.
            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                MdlColorPalette.LoadPalette(DlgOpen.FileName)

            End If

        End With

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to modify Settings
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbSettings_Click(sender As Object, e As EventArgs) Handles TsbSettings.Click

        ' Belt-and-suspenders guard (issue #67): this button is already unreachable while a batch
        ' operation is running, since the batch dialogs are modal (ShowDialog) and block FrmMain for
        ' their whole duration - but that safety currently depends on that UI structure staying as-is
        ' (see the comment on BlnBatchOperationRunning in MdlSettings.vb). This makes the same
        ' guarantee explicit here too, in case that ever changes.
        If BlnBatchOperationRunning = True Or BlnTaskRunning = True Then
            Exit Sub
        End If

        ' Show Settings window
        FrmSettings.ShowDialog()

    End Sub

    ''' <summary>
    ''' Handles clicking a menu item in the list of 8-color palettes
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">ToolStripItemClickedEventArgs</param>
    Private Sub TsbOpenPalBldg8_DropDownItemClicked(sender As Object, e As ToolStripItemClickedEventArgs) Handles TsbOpenPalBldg8.DropDownItemClicked

        ' Load color palette (in its own window)
        MdlColorPalette.LoadPalette(Cfg_Path_ColorPals8 & "\" & e.ClickedItem.Text)

    End Sub

    ''' <summary>
    ''' Handles clicking a menu item in the list of 16-color palettes
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">TooLStripItemClickedEventArgs</param>
    Private Sub TsbOpenPalBldg16_DropDownItemClicked(sender As Object, e As ToolStripItemClickedEventArgs) Handles TsbOpenPalBldg16.DropDownItemClicked

        ' Load color palette (in its own window)
        MdlColorPalette.LoadPalette(Cfg_Path_ColorPals16 & "\" & e.ClickedItem.Text)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to start batch conversion (ZT1 Graphic - PNG)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbBatchConversion_Click(sender As Object, e As EventArgs) Handles TsbBatchConversion.Click

        ' Show window to start batch conversion
        FrmBatchConversion.ShowDialog(Me)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to pick a ZT1 Graphic to use as background
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbPreview_BGGraphic_Click(sender As Object, e As EventArgs) Handles TsbPreview_BGGraphic.Click

        Try

        ' Show dialog
        With DlgOpen
            .Title = "Pick a ZT1 Graphic"
            .DefaultExt = ""
            .Filter = "All files|*.*"

            .FileName = ""
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            ' If user didn't cancel, load background graphic.
            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel AndAlso MdlZTStudioUI.CanOpenGraphic(.FileName) = True Then

                ' Add background graphic. It's not remembered as the last used graphic, since that one is opened at the next start.
                Dim ObjGraphic As New ClsGraphic(Nothing)
                ObjGraphic.Read(.FileName)
                EditorBgGraphic = ObjGraphic

                ' Update preview. No need to update frame info, button states (GUI)
                MdlZTStudioUI.UpdatePreview(False, False)

            End If

        End With

        Catch ex As Exception
            MdlZTStudio.HandledError(Me.GetType().FullName, "TsbPreview_BGGraphic_Click", "Could not open the background graphic.", False, ex)
        End Try

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to add a new empty frame. (or on right click: to immediately add PNG as new frame)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_Add_Click(sender As Object, e As EventArgs) Handles TsbFrame_Add.Click

        ' Add a new frame after the currently displayed one, and select it
        EditorGraphic.Frames.Insert(TbFrames.Value, New ClsFrame(EditorGraphic))
        MdlZTStudioUI.UpdatePreview(True, True, TbFrames.Value)

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to delete an existing frame
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_Delete_Click(sender As Object, e As EventArgs) Handles TsbFrame_Delete.Click

        ' At least one frame is needed, in addition to the background frame
        If EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame <= 1 Then
            Exit Sub
        End If

        ' If it was the last frame, the previous one is selected
        EditorGraphic.Frames.RemoveAt(TbFrames.Value - 1)
        MdlZTStudioUI.UpdatePreview(True, True, TbFrames.Value - 1)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to show the next frame
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_IndexIncrease_Click(sender As Object, e As EventArgs) Handles TsbFrame_IndexIncrease.Click

        ' Change handled in slider control (will trigger GUI and frameinfo updates)
        If TbFrames.Value < TbFrames.Maximum Then
            TbFrames.Value += 1
        End If

    End Sub

    ''' <summary>
    ''' Shared by the four TsbFrame_Offset{Up,Down,Left,Right}_MouseDown handlers below, which
    ''' previously each repeated the same "right-click = fast nudge, otherwise a single pixel"
    ''' logic, differing only in which Point they passed to UpdateOffsets().
    ''' </summary>
    ''' <param name="e">MouseEventArgs from the triggering MouseDown event.</param>
    ''' <param name="PntNormal">Offset to apply on a normal (left) click.</param>
    ''' <param name="PntFast">Offset to apply on a right click.</param>
    Private Sub NudgeFrameOffset(e As MouseEventArgs, PntNormal As Point, PntFast As Point)

        If (e.Button = Windows.Forms.MouseButtons.Right) Then
            EditorFrame.UpdateOffsets(PntFast)
        Else
            EditorFrame.UpdateOffsets(PntNormal)
        End If

        MdlZTStudioUI.UpdatePreview(True, False)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to move the frame contents up
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbFrame_OffsetUp_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbFrame_OffsetUp.MouseDown
        NudgeFrameOffset(e, New Point(0, 1), New Point(0, 16))
    End Sub

    ''' <summary>
    ''' Handles toolbar button click to move the frame contents down
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbFrame_OffsetDown_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbFrame_OffsetDown.MouseDown
        NudgeFrameOffset(e, New Point(0, -1), New Point(0, -16))
    End Sub

    ''' <summary>
    ''' Handles toolbar button click to move the frame contents to the left
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbFrame_OffsetLeft_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbFrame_OffsetLeft.MouseDown
        NudgeFrameOffset(e, New Point(1, 0), New Point(16, 0))
    End Sub

    ''' <summary>
    ''' Handles toolbar button click to move the frame contents to the right
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbFrame_OffsetRight_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbFrame_OffsetRight.MouseDown
        NudgeFrameOffset(e, New Point(-1, 0), New Point(-16, 0))
    End Sub

    ''' <summary>
    ''' Handles toolbar button click to indicate whether this graphic has an extra frame or not
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbGraphic_ExtraFrame_Click(sender As Object, e As EventArgs) Handles TsbGraphic_ExtraFrame.Click

        ' Toggle between 0 and 1.
        EditorGraphic.HasBackgroundFrame = CByte(1 - EditorGraphic.HasBackgroundFrame)

        ' The background frame can not be selected. If it was visible, the previous frame is shown.
        MdlZTStudioUI.UpdatePreview(True, True)

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to show the previous frame
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_IndexDecrease_Click(sender As Object, e As EventArgs) Handles TsbFrame_IndexDecrease.Click

        ' Change handled in slider control (will trigger GUI and frameinfo updates)
        If TbFrames.Value > TbFrames.Minimum Then
            TbFrames.Value -= 1
        End If

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to delete PNG files in the root folder
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbDelete_PNG_Click(sender As Object, e As EventArgs) Handles TsbDelete_PNG.Click

        Me.DeleteFiles("PNG files", MdlBatch.FindFiles(Cfg_Path_Root, ".png"))

    End Sub

    ''' <summary>
    ''' Handles toolbar button click to delete ZT1 Graphic files and color palettes in the root folder
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbDelete_ZT1Files_Click(sender As Object, e As EventArgs) Handles TsbDelete_ZT1Files.Click

        ' Cleanup ZT1 Graphics, color palettes and .ani files
        Dim LstFiles As Generic.List(Of String) = MdlBatch.FindGraphics(Cfg_Path_Root)
        LstFiles.AddRange(MdlBatch.FindFiles(Cfg_Path_Root, ".pal"))
        LstFiles.AddRange(MdlBatch.FindFiles(Cfg_Path_Root, ".ani"))
        Me.DeleteFiles("ZT1 Graphics, color palettes and .ani files", LstFiles)

    End Sub



    ''' <summary>
    ''' Handles footprint (X) selection change
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_fpX_SelectedIndexChanged(sender As Object, e As EventArgs) Handles TsbFrame_fpX.SelectedIndexChanged

        ' Update setting and remember
        Cfg_grid_footPrintX = TsbFrame_fpX.Text
        MdlConfig.Write()

        ' Update preview. Update frame info, not GUI (button states etc)
        MdlZTStudioUI.UpdatePreview(True, False)

    End Sub

    ''' <summary>
    ''' Handles footprint (Y) selection change
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_fpY_SelectedIndexChanged(sender As Object, e As EventArgs) Handles TsbFrame_fpY.SelectedIndexChanged

        ' Update setting and remember
        Cfg_grid_footPrintY = TsbFrame_fpY.Text
        MdlConfig.Write()

        ' Update preview. Update frame info, not GUI (button states etc)
        MdlZTStudioUI.UpdatePreview(True, False)

    End Sub


    ''' <summary>
    ''' Handles double clicking a color in the datagridview (color palette on the right)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">DataGridViewCellEventArgs</param>
    Private Sub DgvPaletteMain_CellDoubleClick(sender As Object, e As DataGridViewCellEventArgs) Handles DgvPaletteMain.CellDoubleClick

        ' Actual row rather than header. Avoid crash.
        If e.RowIndex > -1 Then

            ' Replace colors
            MdlColorPalette.ReplaceColor(e.RowIndex)

        End If

    End Sub


    ''' <summary>
    ''' Handles clicking a color in the datagridview (color palette on the right), triggers menu
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">DataGridViewCellEventArgs</param>
    Private Sub DgvPaletteMain_CellMouseClick(sender As Object, e As DataGridViewCellMouseEventArgs) Handles DgvPaletteMain.CellMouseClick

        If e.RowIndex <> -1 Then

            ' Set selected
            DgvPaletteMain.Rows(e.RowIndex).Selected = True

        End If


        If e.Button = Windows.Forms.MouseButtons.Right And e.RowIndex > -1 Then

            ' Which options to move the color up, down or to the end are enabled?
            ' The transparent color always has index 0.
            mnuPal_MoveDown.Visible = (e.RowIndex > 0 And e.RowIndex < DgvPaletteMain.Rows.Count - 1)
            mnuPal_MoveEnd.Visible = (e.RowIndex > 0 And e.RowIndex < DgvPaletteMain.Rows.Count - 1)
            mnuPal_MoveUp.Visible = (e.RowIndex > 1)

            ' Display menu
            MnuPal.Show(Cursor.Position)

        End If

    End Sub

    ''' <summary>
    ''' Handles clicking 'move color up' in the palette menu.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_MoveUp_Click(sender As Object, e As EventArgs) Handles mnuPal_MoveUp.Click

        MdlColorPalette.MoveColor(DgvPaletteMain.SelectedRows(0).Index, DgvPaletteMain.SelectedRows(0).Index - 1)

    End Sub

    ''' <summary>
    ''' Handles clicking 'move color down' in the palette menu.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_MoveDown_Click(sender As Object, e As EventArgs) Handles mnuPal_MoveDown.Click

        MdlColorPalette.MoveColor(DgvPaletteMain.SelectedRows(0).Index, DgvPaletteMain.SelectedRows(0).Index + 1)

    End Sub


    ''' <summary>
    ''' Handles clicking 'replace color' in the palette menu.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_Replace_Click(sender As Object, e As EventArgs) Handles mnuPal_Replace.Click

        MdlColorPalette.ReplaceColor(DgvPaletteMain.SelectedRows(0).Index)


    End Sub

    ''' <summary>
    ''' Handles clicking 'move color to the end' in the palette menu.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_MoveEnd_Click(sender As Object, e As EventArgs) Handles mnuPal_MoveEnd.Click

        MdlColorPalette.MoveColor(DgvPaletteMain.SelectedRows(0).Index, EditorGraphic.ColorPalette.Colors.Count - 1)


    End Sub

    ''' <summary>
    ''' Handles clicking 'add color' in the palette menu.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_Add_Click(sender As Object, e As EventArgs) Handles mnuPal_Add.Click

        ' Add after this entry
        MdlColorPalette.AddColor(DgvPaletteMain.SelectedRows(0).Index)

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to import a PNG image into the current frame (or a new one if right click)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbFrame_ImportPNG_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbFrame_ImportPNG.MouseDown

        ' Shortcut to create a new frame first, then import the PNG to it.

        If (e.Button = Windows.Forms.MouseButtons.Right) Then
            ' Add frame
            Dim ObjFrame As New ClsFrame(EditorGraphic)

            ' Add the frame after the existing one(s)
            EditorGraphic.Frames.Insert(TbFrames.Value, ObjFrame)

            ' Update current preview. Update frame info (offsets), GUI (button states, counts etc)
            MdlZTStudioUI.UpdatePreview(True, True, TbFrames.Value)

        End If

        With DlgOpen
            .Title = "Pick a .PNG file"
            .DefaultExt = ""
            .Filter = "PNG files|*.png"

            ' Suggest directory of most recently opened PNG. GetInitialDirectory() already
            ' falls back to Cfg_Path_Root if Cfg_Path_RecentPNG is empty/invalid/gone.
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentPNG)

            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then


                If System.IO.File.Exists(DlgOpen.FileName) = True Then

                    If Path.GetExtension(DlgOpen.FileName).ToLower() <> ".png" Then

                        Dim StrMessage As String = "" &
                            "You selected a file with the extension '" & Path.GetExtension(DlgOpen.FileName) & "'." & vbCrLf &
                            "You need a file with a .PNG extension."

                        MdlZTStudio.HandledError(Me.GetType().FullName, "TsbFrame_ImportPNG_MouseDown", StrMessage)

                    Else

                        ' OK
                        EditorFrame.LoadPNG(DlgOpen.FileName)

                        ' Draw first frame 
                        MdlZTStudioUI.UpdatePreview(True, True)

                        ' Show main color palette (new colors may have been added)
                        EditorFrame.Parent.ColorPalette.FillPaletteGrid(DgvPaletteMain)

                        ' Remember
                        Cfg_Path_RecentPNG = New System.IO.FileInfo(DlgOpen.FileName).Directory.FullName
                        MdlConfig.Write()


                    End If
                Else
                    MdlZTStudio.HandledError(Me.GetType().FullName, "TsbFrame_ImportPNG_MouseDown", "File does not exist.", False)

                End If

            End If


        End With


    End Sub




    ''' <summary>
    ''' Handles toolbar button click to import a PNG image into the current frame (or a new one if right click)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_ExportPNG_Click(sender As Object, e As EventArgs) Handles mnuPal_ExportPNG.Click

        With DlgSave

            .Title = "Save as a PNG Color Palette"
            .DefaultExt = ".png"
            .Filter = "PNG Color Palette files (*.png)|*.png|All files|*.*"

            ' By default same directory as most recently picked ZT1 Graphic
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                ' Export the frame to a PNG image
                EditorGraphic.ColorPalette.ExportToPNG(DlgSave.FileName)

            End If

        End With

    End Sub



    ''' <summary>
    ''' Handles menu click to import a PNG image as a color palette
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_ImportPNG_Click(sender As Object, e As EventArgs) Handles mnuPal_ImportPNG.Click



        With DlgOpen

            .Title = "Pick a PNG Color Palette"
            .DefaultExt = ".png"
            .Filter = "PNG Color Palette files (*.png)|*.png|All files|*.*"

            ' By default, specify directory of last chosen PNG file
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentPNG)


            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                ' Replace palette file (should trigger a re-draw AFTERWARDS )
                ' Forcefully add colors (some might be the same, after a recolor)
                EditorGraphic.ColorPalette.ImportFromPNG(DlgOpen.FileName)

                ' Update color list on the right
                EditorGraphic.ColorPalette.FillPaletteGrid(DgvPaletteMain)


                ' Now after the color palette has been replaced, our preview must be updated
                MdlZTStudioUI.UpdatePreview(True, True)

            End If

        End With

    End Sub


    ''' <summary>
    ''' Handles menu click to save as a ZT1 Color palette
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_SavePAL_Click(sender As Object, e As EventArgs) Handles mnuPal_SavePAL.Click

        With DlgSave

            .Title = "Save as a ZT1 Color Palette"
            .DefaultExt = ".pal"
            .Filter = "ZT1 Color Palette files (*.pal)|*.pal|All files|*.*"
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            ' If user didn't cancel, create ZT1 Color palette
            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                EditorGraphic.ColorPalette.WritePal(DlgSave.FileName, True)

            End If


        End With

    End Sub

    ''' <summary>
    ''' Handles menu click to import a GIMP Color Palette
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub MnuPal_ImportGimpPalette_Click(sender As Object, e As EventArgs) Handles mnuPal_ImportGimpPalette.Click

        With DlgOpen

            .Title = "Pick a GIMP Color Palette"
            .DefaultExt = ".gpl"
            .Filter = "GIMP Color Palette (*.gpl)|*.gpl|All files|*.*"

            ' Uses most recent ZT1 Graphic path
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            ' If user didn't cancel, import GIMP Palette
            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                ' Replace palette file (should trigger a redraw of coreImageBitmap)
                ' Forcefully add colors (some might be the same, after a recolor)
                EditorGraphic.ColorPalette.ImportFromGIMPPalette(DlgOpen.FileName)

                ' Update color list on the right and the preview
                MdlColorPalette.UpdateMainWindow()

            End If

        End With

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to batch rotation fix a set of graphics
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbBatchRotFix_Click(sender As Object, e As EventArgs) Handles TsbBatchRotFix.Click
        FrmBatchOffsetFix.ShowDialog(Me)

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to create a new ZT1 Graphic from scratch
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>

    Private Sub TsbZT1New_Click(sender As Object, e As EventArgs) Handles TsbZT1New.Click

        ' New ZT1 Graphic
        EditorGraphic = New ClsGraphic(Nothing)

        ' Always start with one frame
        EditorFrame = New ClsFrame(EditorGraphic)
        EditorGraphic.Frames.Add(EditorFrame)

        ' Update/reset color palette
        EditorGraphic.ColorPalette.FillPaletteGrid(DgvPaletteMain)
        Me.WatchGraphic()

        ' Update preview
        MdlZTStudioUI.UpdatePreview(True, True, 0)

    End Sub


    ''' <summary>
    ''' Handles toolbar button click to save as a ZT1 Graphic
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub TsbZT1Write_MouseDown(sender As Object, e As MouseEventArgs) Handles TsbZT1Write.MouseDown

        If EditorGraphic.Frames.Count = 0 Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "TsbZT1Write_MouseDown", "You can't create a ZT1 Graphic without adding a frame first.")
            Exit Sub
        End If

        If (e.Button = Windows.Forms.MouseButtons.Right) Then

            ' Shortcut to saving directly
            If File.Exists(EditorGraphic.FileName) = True Then

                ' Save graphic (existing graphic, overwrite)
                Me.SaveGraphic(EditorGraphic.FileName)

                'No need to continue
                Exit Sub

            End If

        End If

        ' Shortcut above failed, go over entire saving process

        ' Where shall we save this ZT1 Graphic?
        With DlgSave
            .Title = "Save ZT1 Graphic"
            .DefaultExt = ""
            .AddExtension = True
            .FileName = Cfg_Path_RecentZT1
            .Filter = "ZT1 Graphics|*"

            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            If .ShowDialog() <> Windows.Forms.DialogResult.Cancel Then

                If Path.GetExtension(DlgSave.FileName).ToLower() <> "" Then
                    MdlZTStudio.HandledError(Me.GetType().FullName, "TsbZT1Write_MouseDown", "A ZT1 Graphic file does not have a file extension.")
                    Exit Sub

                End If

                If Me.SaveGraphic(DlgSave.FileName) = False Then
                    Exit Sub
                End If

                ' Remember
                Cfg_Path_RecentZT1 = DlgSave.FileName
                MdlConfig.Write()

                ' What has been opened, might need to be saved.
                DlgOpen.FileName = DlgSave.FileName

                ' Might be a new file, so update root folder and select this.
                If MdlZTStudioUI.SelectInExplorerPane(DlgSave.FileName) = False Then
                    MdlZTStudioUI.UpdateExplorerPane()
                    MdlZTStudioUI.SelectInExplorerPane(DlgSave.FileName)
                End If

            End If

        End With

    End Sub



    ''' <summary>
    ''' Handles check change to start/stop playing animation
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub ChkPlayAnimation_CheckedChanged(sender As Object, e As EventArgs) Handles ChkPlayAnimation.CheckedChanged

        ' The timer follows the animation speed of the graphic, see UpdateAnimationInterval()
        TmrAnimation.Enabled = ChkPlayAnimation.Checked

        ' Buttons are not updated during the animation
        If ChkPlayAnimation.Checked = False Then
            MdlZTStudioUI.UpdatePreview(True, True)
        End If

    End Sub



    ''' <summary>
    ''' Handles selection of a graphic in the Explorer Pane
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">TreeViewEventArgs</param>
    Private Sub TVExplorer_AfterSelect(sender As Object, e As TreeViewEventArgs) Handles TVExplorer.AfterSelect

        MdlZTStudio.Trace(Me.GetType().FullName, "TVExplorer_AfterSelect", "Selected node " & e.Node.Text & " -> " & e.Node.Name)

        ' If the selected item is a ZT1 Graphic file, load?
        If Regex.IsMatch(e.Node.Text, "[0-9A-z]") = True And e.Node.ImageIndex = 0 Then

            ' Same handling as ZT1 open graphic button (but don't do loop: selection also happens on form load)
            If Strings.LCase(EditorGraphic.FileName) <> Strings.LCase(Cfg_Path_Root & "\" & e.Node.Name) Then
                MdlZTStudioUI.LoadGraphic(Cfg_Path_Root & "\" & e.Node.Name)
            End If

        End If

    End Sub



    ''' <summary>
    ''' Handles Leave event of toolstrip textbox animation speed. Resets animation speed textbox.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TstZT1_AnimSpeed_Leave(sender As Object, e As EventArgs) Handles TstZT1_AnimSpeed.Leave

        ' If nothing has been confirmed ([Enter]), reset original value
        TstZT1_AnimSpeed.Text = EditorGraphic.AnimationSpeed


    End Sub

    ''' <summary>
    ''' Handles confirmation of new offset (on Enter)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">KeyEventArgs</param>
    Private Sub TstOffsetX_KeyDown(sender As Object, e As KeyEventArgs) Handles TstOffsetX.KeyDown

        ' On enter
        If e.KeyCode <> Keys.Enter Then
            Exit Sub
        End If

        ' Suspend checking, user is most likely still busy changing this value
        If TstOffsetX.Text = "" Then
            Exit Sub
        End If

        Dim IntOffset As Integer
        If Integer.TryParse(TstOffsetX.Text, IntOffset) = False OrElse MdlFormat.IsValidOffset(IntOffset) = False Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "TstOffsetX_KeyDown", "Offset should be a numerical value between " & Short.MinValue & " and " & Short.MaxValue & ".")
            Exit Sub
        End If

        ' UpdateOffsets() takes changes, not final coordinates
        ' Get the difference
        Dim IntDifference As Integer = IntOffset - EditorFrame.OffsetX

        EditorFrame.UpdateOffsets(New Point(IntDifference, 0))

        MdlZTStudioUI.UpdatePreview(True, False)

    End Sub


    ''' <summary>
    ''' Handles confirmation of new offset (on Enter)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">KeyEventArgs</param>
    Private Sub TstOffsetY_KeyDown(sender As Object, e As KeyEventArgs) Handles TstOffsetY.KeyDown

        ' On enter
        If e.KeyCode <> Keys.Enter Then
            Exit Sub
        End If

        ' Suspend checking, user is most likely still busy changing this value
        If TstOffsetY.Text = "" Then
            Exit Sub
        End If

        Dim IntOffset As Integer
        If Integer.TryParse(TstOffsetY.Text, IntOffset) = False OrElse MdlFormat.IsValidOffset(IntOffset) = False Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "TstOffsetY_KeyDown", "Offset should be a numerical value between " & Short.MinValue & " and " & Short.MaxValue & ".")
            Exit Sub
        End If

        ' UpdateOffsets() takes changes, not final coordinates
        ' Get the difference
        Dim IntDifference As Integer = IntOffset - EditorFrame.OffsetY

        EditorFrame.UpdateOffsets(New Point(0, IntDifference))

        MdlZTStudioUI.UpdatePreview(True, False)

    End Sub


    ''' <summary>
    ''' Handles Leave event of toolstrip textbox offset X. Resets offset value in textbox.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TstOffsetX_Leave(sender As Object, e As EventArgs) Handles TstOffsetX.Leave

        ' If nothing has been confirmed ([Enter]), reset original value
        TstOffsetX.Text = EditorFrame.OffsetX

    End Sub



    ''' <summary>
    ''' Handles Leave event of toolstrip textbox offset Y. Resets offset
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TstOffsetY_Leave(sender As Object, e As EventArgs) Handles TstOffsetY.Leave

        ' If nothing has been confirmed ([Enter]), reset original value
        TstOffsetY.Text = EditorFrame.OffsetY

    End Sub


    ''' <summary>
    ''' Handles confirmation of new animation speed (on Enter)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">KeyEventArgs</param>
    Private Sub TstZT1_AnimSpeed_KeyDown(sender As Object, e As KeyEventArgs) Handles TstZT1_AnimSpeed.KeyDown

        If e.KeyCode <> Keys.Enter Then
            ' Not confirming by pressing [Enter]
            Exit Sub
        End If


        ' User is just changing value, don't be too strict on empty values.
        If TstZT1_AnimSpeed.Text = "" Then
            Exit Sub
        End If

        ' Theoretically, the interval could be much higher.
        ' In practical ways, it should never be.
        Dim IntSpeed As Integer
        If Integer.TryParse(TstZT1_AnimSpeed.Text, IntSpeed) = False OrElse IntSpeed < 1 OrElse IntSpeed > 1000 Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "TstZT1_AnimSpeed_KeyDown", "Invalid value for animation speed. Expecting a value between 1 and 1000 milliseconds.")
            Exit Sub
        End If

        ' Seems to be okay, numeric and within range.
        EditorGraphic.AnimationSpeed = IntSpeed
        MdlZTStudioUI.UpdateGUI("Animation speed changed")

    End Sub

    ''' <summary>
    ''' Toggle option to enforce offsets on each frame in the loaded ZT1 Graphic
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TsbFrame_OffsetAll_Click(sender As Object, e As EventArgs) Handles TsbFrame_OffsetAll.Click

        TsbFrame_OffsetAll.Checked = Not TsbFrame_OffsetAll.Checked ' Change toggle
        Cfg_editor_rotFix_individualFrame = CByte(TsbFrame_OffsetAll.Checked * -1)
        MdlConfig.Write()


    End Sub

    ''' <summary>
    ''' Doubleclick on Explorer Pane may open .pal file
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TVExplorer_DoubleClick(sender As Object, e As EventArgs) Handles TVExplorer.DoubleClick

        If IsNothing(TVExplorer.SelectedNode) = False Then

            ' Open .pal file
            If Regex.IsMatch(TVExplorer.SelectedNode.Name, ".*\.pal$", RegexOptions.IgnoreCase) = True Then
                MdlColorPalette.LoadPalette(Cfg_path_Root & "\" & TVExplorer.SelectedNode.Name)
            End If

        End If

    End Sub

    ''' <summary>
    ''' Events on form closing (ZT Studio exiting)
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">FormClosingEventArgs</param>
    Private Sub FrmMain_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing

        ' Due to new implementations, some processes might still be running
        Environment.Exit(0)

    End Sub

    ''' <summary>
    ''' Handles manual refreshing of Explorer Pane
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub CmdUpdateExplorerPane_Click(sender As Object, e As EventArgs) Handles CmdUpdateExplorerPane.Click
        MdlZTStudioUI.UpdateExplorerPane()
    End Sub
End Class

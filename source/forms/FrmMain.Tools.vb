Option Explicit On

Imports System.IO

''' <summary>
''' Main user interface: preview with zoom, the "Tools" menu and following the open graphic
''' </summary>
Partial Public Class FrmMain

    Private Const IntMinZoom As Integer = 25
    Private Const IntMaxZoom As Integer = 800
    Private ReadOnly ArrZoomLevels As Integer() = {25, 50, 75, 100, 150, 200, 300, 400, 600, 800}

    Private BmPreview As ClsDirectBitmap = Nothing ' Image which is currently shown
    Private PntPan As New Point(0, 0) ' Moves the image, in pixels on the screen
    Private PntDragStart As Point

    Private MnuZoom As ToolStripMenuItem
    Private WithEvents TmrWatch As New Timer With {.Interval = 1000}
    Private StrWatchedVersion As String = "" ' Version of the files when the graphic was opened or saved
    Private StrLastSeenVersion As String = "" ' Version of the files during the previous check

    ' === Preview

    ''' <summary>
    ''' Shows an image in the preview. The previous one is released.
    ''' </summary>
    ''' <param name="BmImage">Image. The center of the grid should be in the center of the image.</param>
    Public Sub ShowPreview(BmImage As ClsDirectBitmap)

        Dim BmPrevious As ClsDirectBitmap = BmPreview
        BmPreview = BmImage
        PicBox.Invalidate()

        If IsNothing(BmPrevious) = False Then
            BmPrevious.Dispose()
        End If

    End Sub

    ''' <summary>
    ''' Where the image is drawn in the preview
    ''' </summary>
    Private Function GetPreviewRectangle() As Rectangle

        Dim IntWidth As Integer = BmPreview.Width * Cfg_Grid_Zoom \ 100
        Dim IntHeight As Integer = BmPreview.Height * Cfg_Grid_Zoom \ 100
        Return New Rectangle((PicBox.Width - IntWidth) \ 2 + PntPan.X, (PicBox.Height - IntHeight) \ 2 + PntPan.Y, IntWidth, IntHeight)

    End Function

    ''' <summary>
    ''' Draws the preview
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">PaintEventArgs</param>
    Private Sub PicBox_Paint(sender As Object, e As PaintEventArgs) Handles PicBox.Paint

        If IsNothing(BmPreview) = True Then
            Exit Sub
        End If

        ' Pixels should stay sharp
        e.Graphics.InterpolationMode = If(Cfg_Grid_Zoom < 100, Drawing2D.InterpolationMode.HighQualityBilinear, Drawing2D.InterpolationMode.NearestNeighbor)
        e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half
        e.Graphics.DrawImage(BmPreview.Bitmap, Me.GetPreviewRectangle())

    End Sub

    ''' <summary>
    ''' The preview is centered
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub PicBox_Resize(sender As Object, e As EventArgs) Handles PicBox.Resize
        PicBox.Invalidate()
    End Sub

    ''' <summary>
    ''' Changes the zoom level
    ''' </summary>
    ''' <param name="IntZoom">Zoom level, as a percentage</param>
    ''' <param name="PntCenter">This position in the preview should not move</param>
    Private Sub SetZoom(IntZoom As Integer, PntCenter As Point)

        IntZoom = Math.Max(IntMinZoom, Math.Min(IntMaxZoom, IntZoom))

        ' Distance from the center of the image to the given position
        Dim IntX As Integer = PntCenter.X - PicBox.Width \ 2
        Dim IntY As Integer = PntCenter.Y - PicBox.Height \ 2
        PntPan.X = IntX - CInt((IntX - PntPan.X) * IntZoom / Cfg_Grid_Zoom)
        PntPan.Y = IntY - CInt((IntY - PntPan.Y) * IntZoom / Cfg_Grid_Zoom)

        Cfg_Grid_Zoom = IntZoom
        Me.UpdateZoomMenu()
        PicBox.Invalidate()

    End Sub

    Private Sub UpdateZoomMenu()

        MnuZoom.Text = "Zoom (" & Cfg_Grid_Zoom & "%)"
        For Each MnuLevel As ToolStripMenuItem In MnuZoom.DropDownItems
            MnuLevel.Checked = (CInt(MnuLevel.Tag) = Cfg_Grid_Zoom)
        Next

    End Sub

    ''' <summary>
    ''' Zooms in or out
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub PicBox_MouseWheel(sender As Object, e As MouseEventArgs) Handles PicBox.MouseWheel

        If e.Delta > 0 Then
            Me.SetZoom(ArrZoomLevels.Where(Function(z) z > Cfg_Grid_Zoom).DefaultIfEmpty(IntMaxZoom).First(), e.Location)
        ElseIf e.Delta < 0 Then
            Me.SetZoom(ArrZoomLevels.Where(Function(z) z < Cfg_Grid_Zoom).DefaultIfEmpty(IntMinZoom).Last(), e.Location)
        End If

    End Sub

    ''' <summary>
    ''' A control only receives the mouse wheel if it has the focus. This also starts moving the image.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub PicBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PicBox.MouseDown
        PicBox.Focus()
        PntDragStart = New Point(e.X - PntPan.X, e.Y - PntPan.Y)
    End Sub

    ''' <summary>
    ''' A control only receives the mouse wheel if it has the focus. Do not interrupt typing.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub PicBox_MouseEnter(sender As Object, e As EventArgs) Handles PicBox.MouseEnter
        If Me.ContainsFocus = True And TstOffsetX.Focused = False And TstOffsetY.Focused = False And TstZT1_AnimSpeed.Focused = False Then
            PicBox.Focus()
        End If
    End Sub

    ''' <summary>
    ''' Shows the image at its actual size, in the center
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub PicBox_DoubleClick(sender As Object, e As EventArgs) Handles PicBox.DoubleClick
        Me.SetZoom(100, New Point(PicBox.Width \ 2, PicBox.Height \ 2))
        PntPan = New Point(0, 0)
        PicBox.Invalidate()
    End Sub

    ''' <summary>
    ''' Handles mouse movements. Moves the image, or shows details about the color below the cursor.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">MouseEventArgs</param>
    Private Sub PicBox_MouseMove(sender As Object, e As MouseEventArgs) Handles PicBox.MouseMove

        If IsNothing(BmPreview) = True Then
            Exit Sub
        End If

        If e.Button = Windows.Forms.MouseButtons.Left Then
            PntPan = New Point(e.X - PntDragStart.X, e.Y - PntDragStart.Y)
            PicBox.Invalidate()
            Exit Sub
        End If

        ' This shows what is visible: it includes the grid, the background frame and the background graphic.
        Dim RectImage As Rectangle = Me.GetPreviewRectangle()
        Dim ObjColor As Color = Color.Transparent
        Dim IntX As Integer = CInt(Math.Floor((e.X - RectImage.X) * 100 / Cfg_Grid_Zoom))
        Dim IntY As Integer = CInt(Math.Floor((e.Y - RectImage.Y) * 100 / Cfg_Grid_Zoom))

        If IntX >= 0 And IntX < BmPreview.Width And IntY >= 0 And IntY < BmPreview.Height Then
            ObjColor = BmPreview.GetPixel(IntX, IntY)
        End If

        If ObjColor.A = 0 Then

            ' Definitely just the background color.
            LblColor.BackColor = PicBox.BackColor
            LblColorDetails.Text = vbNullString
            Exit Sub

        End If

        ' -1 (not found) is a legitimate result here (e.g. hovering a background/grid color not in the palette)
        Dim IntColorIndex As Integer
        EditorGraphic.ColorPalette.TryGetColorIndex(ObjColor, IntColorIndex)

        LblColor.BackColor = ObjColor
        LblColorDetails.Text = "" &
            "Coordinates: x: " & IntX & " , y: " & IntY & vbCrLf &
            "RGB: " & ObjColor.R & "," & ObjColor.G & "," & ObjColor.B & vbCrLf &
            "Index in .pal file: # " & IntColorIndex & vbCrLf &
            "VB.Net: " & ObjColor.ToArgb()

    End Sub

    ''' <summary>
    ''' Makes sure the timer follows the animation speed of the graphic
    ''' </summary>
    Public Sub UpdateAnimationInterval()

        ' 0 is not a valid interval, and Windows can not keep up with very low ones
        Dim IntInterval As Integer = Math.Max(15, EditorGraphic.AnimationSpeed)
        If TmrAnimation.Interval <> IntInterval Then
            TmrAnimation.Interval = IntInterval
        End If

    End Sub

    ' === Tools menu

    ''' <summary>
    ''' Lists the color palettes with 8 and 16 colors
    ''' </summary>
    Public Sub UpdatePaletteMenus()
        FillPaletteMenu(TsbOpenPalBldg8, Cfg_Path_ColorPals8)
        FillPaletteMenu(TsbOpenPalBldg16, Cfg_Path_ColorPals16)
    End Sub

    Private Shared Sub FillPaletteMenu(ObjMenu As ToolStripDropDownItem, StrFolder As String)

        ObjMenu.DropDownItems.Clear()

        ' Built as an array and added via AddRange() in one call, instead of one .Add() per
        ' item (each of which can trigger its own layout pass on the dropdown).
        If Directory.Exists(StrFolder) = True Then
            ObjMenu.DropDownItems.AddRange(Directory.GetFiles(StrFolder, "*.pal").Select(Function(f) New ToolStripMenuItem(Path.GetFileName(f))).ToArray())
        End If

    End Sub

    ''' <summary>
    ''' Creates the menu with tools
    ''' </summary>
    Private Sub CreateToolsMenu()

        Dim MnuTools As New ToolStripDropDownButton("Tools") With {.DisplayStyle = ToolStripItemDisplayStyle.Text, .Font = TslMisc.Font}

        AddTool(MnuTools, "All views in this folder...", "Shows all views side by side", Sub() ShowTool(New FrmViews()))
        AddTool(MnuTools, "Preview replaceable colors...", "Shows this graphic in all colors of the game", Sub() ShowTool(New FrmRecolor()))
        AddTool(MnuTools, "Restore original colors", "Undo the preview of replaceable colors", Sub() MdlColorPalette.RestoreColors())
        AddTool(MnuTools, "Compare with another graphic...", "Shows the differences between two graphics", Sub() Me.CompareGraphic())
        MnuTools.DropDownItems.Add(New ToolStripSeparator())

        AddTool(MnuTools, "Optimize this graphic", "Makes this graphic smaller without changing how it looks", Sub() Me.OptimizeGraphic())
        AddTool(MnuTools, "Switch shadow format", "Only for graphics with black pixels, for example the shadows of Marine Mania", Sub() Me.SwitchShadowFormat())
        MnuTools.DropDownItems.Add(New ToolStripSeparator())

        AddTool(MnuTools, "Validate root folder...", "Checks all graphics, color palettes and .ani files",
            Sub() FrmReport.RunTask(Me, "Validate root folder", Function(p, t) MdlValidate.Validate(Cfg_Path_Root, p, t)))
        AddTool(MnuTools, "Optimize root folder...", "Makes all graphics smaller without changing how they look",
            Sub()
                If MdlZTStudio.Confirm("All ZT1 Graphics in the root folder will be saved again:" & vbCrLf & Cfg_Path_Root & vbCrLf & vbCrLf & "Continue?", "Optimize root folder") = True Then
                    FrmReport.RunTask(Me, "Optimize root folder", Function(p, t) MdlTasks.OptimizeGraphics(Cfg_Path_Root, p, t))
                End If
            End Sub)
        AddTool(MnuTools, "Create .ztd file from root folder...", "Creates a file which can be used in the game", Sub() Me.CreateZtd())
        AddTool(MnuTools, "Extract .ztd file...", "Extracts a file of the game", Sub() Me.ExtractZtd())
        MnuTools.DropDownItems.Add(New ToolStripSeparator())

        Dim MnuReload As ToolStripMenuItem = AddTool(MnuTools, "Reload automatically", "Reload this graphic if another program changes it",
            Sub(ObjItem As ToolStripMenuItem)
                Cfg_Editor_AutoReload = CByte(1 - Cfg_Editor_AutoReload)
                ObjItem.Checked = (Cfg_Editor_AutoReload = 1)
                MdlConfig.Write()
            End Sub)
        MnuReload.Checked = (Cfg_Editor_AutoReload = 1)

        MnuZoom = New ToolStripMenuItem("Zoom") With {.ToolTipText = "Or use the mouse wheel above the preview. Drag to move, double click to reset."}
        For Each IntLevel As Integer In ArrZoomLevels
            Dim MnuLevel As ToolStripMenuItem = AddTool(MnuZoom, IntLevel & "%", "",
                Sub(ObjItem As ToolStripMenuItem) Me.SetZoom(CInt(ObjItem.Tag), New Point(PicBox.Width \ 2, PicBox.Height \ 2)))
            MnuLevel.Tag = IntLevel
        Next
        MnuTools.DropDownItems.Add(MnuZoom)
        Me.UpdateZoomMenu()

        AddTool(MnuTools, "Open log file", "Details about errors and the last actions",
            Sub()
                If File.Exists(MdlZTStudio.StrLogFilePath) = True Then
                    Process.Start("notepad.exe", """" & MdlZTStudio.StrLogFilePath & """")
                Else
                    MdlZTStudio.InfoBox(Me.GetType().FullName, "CreateToolsMenu", "The log file does not exist yet.")
                End If
            End Sub)

        TsTools.Items.Insert(TsTools.Items.IndexOf(TsbSettings), MnuTools)
        TmrWatch.Enabled = True

    End Sub

    Private Shared Function AddTool(MnuParent As ToolStripDropDownItem, StrText As String, StrToolTip As String, ActClick As Action(Of ToolStripMenuItem)) As ToolStripMenuItem

        Dim MnuItem As New ToolStripMenuItem(StrText) With {.ToolTipText = StrToolTip}
        AddHandler MnuItem.Click, Sub(sender As Object, e As EventArgs) ActClick(MnuItem)
        MnuParent.DropDownItems.Add(MnuItem)
        Return MnuItem

    End Function

    ''' <summary>
    ''' Shows a window which uses the open graphic
    ''' </summary>
    Private Sub ShowTool(ObjForm As Form)

        Using ObjForm
            If EditorGraphic.Frames.All(Function(f) f.CoreImageBytes.Length = 0) = True Then
                MdlZTStudio.InfoBox(Me.GetType().FullName, "ShowTool", "Open a ZT1 Graphic first.")
                Exit Sub
            End If
            ObjForm.Icon = Me.Icon
            ObjForm.ShowDialog(Me)
        End Using

    End Sub

    Private Sub CompareGraphic()

        With DlgOpen
            .Title = "Pick a ZT1 Graphic to compare with"
            .DefaultExt = ""
            .Filter = "All files|*.*"
            .FileName = ""
            .InitialDirectory = GetInitialDirectory(Cfg_Path_RecentZT1)

            If .ShowDialog() <> DialogResult.OK OrElse MdlZTStudioUI.CanOpenGraphic(.FileName) = False Then
                Exit Sub
            End If

            Dim ObjGraphic As New ClsGraphic(Nothing)
            ObjGraphic.Read(.FileName)
            ShowTool(New FrmCompare(ObjGraphic))

        End With

    End Sub

    Private Sub OptimizeGraphic()

        Dim IntSaved As Integer = EditorGraphic.Optimize(EditorGraphic.FileName <> vbNullString AndAlso MdlTasks.UsesBackgroundFrames(EditorGraphic.FileName))
        MdlZTStudioUI.UpdatePreview(True, True)
        MdlZTStudio.InfoBox(Me.GetType().FullName, "OptimizeGraphic", If(IntSaved > 0, "This graphic is now " & IntSaved & " bytes smaller. Save it to keep this result.", "This graphic is already as small as possible."))

    End Sub

    Private Sub SwitchShadowFormat()

        Dim BlnShadow As Boolean = Not EditorGraphic.Frames.All(Function(f) f.IsShadowFormat)
        EditorGraphic.SetShadowFormat(BlnShadow)
        MdlColorPalette.UpdateMainWindow()
        MdlZTStudio.InfoBox(Me.GetType().FullName, "SwitchShadowFormat", "This graphic now uses the " & If(BlnShadow, "shadow", "regular") & " format. Save it to keep this result.")

    End Sub

    Private Sub CreateZtd()

        With DlgSave
            .Title = "Create .ztd file"
            .DefaultExt = ".ztd"
            .AddExtension = True
            .FileName = ""
            .Filter = "Zoo Tycoon files (*.ztd)|*.ztd"
            If .ShowDialog() = DialogResult.OK Then
                Dim StrFileName As String = .FileName
                FrmReport.RunTask(Me, "Create .ztd file", Function(p, t) MdlZtd.Create(Cfg_Path_Root, StrFileName, p, t))
            End If
        End With

    End Sub

    Private Sub ExtractZtd()

        With DlgOpen
            .Title = "Pick a .ztd file"
            .DefaultExt = ".ztd"
            .FileName = ""
            .Filter = "Zoo Tycoon files (*.ztd)|*.ztd|All files|*.*"
            If .ShowDialog() <> DialogResult.OK Then
                Exit Sub
            End If
        End With

        Using DlgFolder As New FolderBrowserDialog With {.SelectedPath = Cfg_Path_Root, .Description = "Select the folder in which the files should be extracted. Existing files " & If(Cfg_Convert_Overwrite = 1, "are replaced.", "are not replaced.")}
            If DlgFolder.ShowDialog(Me) = DialogResult.OK Then
                Dim StrFileName As String = DlgOpen.FileName
                Dim StrFolder As String = DlgFolder.SelectedPath
                FrmReport.RunTask(Me, "Extract .ztd file", Function(p, t) MdlZtd.Extract(StrFileName, StrFolder, p, t))
                MdlZTStudioUI.UpdateExplorerPane()
            End If
        End Using

    End Sub

    ''' <summary>
    ''' Deletes files, after confirmation
    ''' </summary>
    ''' <param name="StrType">Description of the files</param>
    ''' <param name="LstFiles">Files</param>
    Private Sub DeleteFiles(StrType As String, LstFiles As Generic.List(Of String))

        If LstFiles.Count = 0 Then
            MdlZTStudio.InfoBox(Me.GetType().FullName, "DeleteFiles", "There are no " & StrType & " in the root folder.")
            Exit Sub
        End If

        If MdlZTStudio.Confirm("Delete " & LstFiles.Count & " files (" & StrType & ") in this folder and all its subfolders?" & vbCrLf & Cfg_Path_Root & vbCrLf & vbCrLf & "This can not be undone.", "Delete files") = False Then
            Exit Sub
        End If

        Dim ObjResult As New ClsBatchResult("Delete files")
        ObjResult.AddMessage("Deleted " & MdlBatch.DeleteFiles(LstFiles, ObjResult) & " files.")
        MdlZTStudioUI.UpdateExplorerPane()
        FrmReport.ShowResult(Me, ObjResult)

    End Sub

    ' === Saving and following the open graphic

    ''' <summary>
    ''' Saves the graphic
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    ''' <returns>Boolean. False if it failed.</returns>
    Private Function SaveGraphic(StrFileName As String) As Boolean

        Try
            MdlTasks.SaveGraphic(StrFileName)
        Catch ex As Exception When MdlZTStudio.IsExpected(ex)
            MdlZTStudio.HandledError(Me.GetType().FullName, "SaveGraphic", MdlZTStudio.GetReason(ex), False, ex)
            Return False
        Finally
            Me.WatchGraphic()
        End Try

        Return True

    End Function

    ''' <summary>
    ''' Identifies the current version of the open graphic and its color palette on disk
    ''' </summary>
    Private Shared Function GetVersionOnDisk() As String

        If EditorGraphic.FileName = vbNullString Then
            Return ""
        End If

        Dim StrVersion As String = ""
        For Each StrFileName As String In {EditorGraphic.FileName, EditorGraphic.ColorPalette.FileName}
            Dim ObjFile As New FileInfo(StrFileName)
            If ObjFile.Exists = False Then
                Return "" ' Another program might be busy replacing it
            End If
            StrVersion &= ObjFile.LastWriteTimeUtc.Ticks & "/" & ObjFile.Length & ";"
        Next
        Return StrVersion

    End Function

    ''' <summary>
    ''' Remembers the current version of the open graphic. Only later changes matter.
    ''' </summary>
    Public Sub WatchGraphic()
        StrWatchedVersion = GetVersionOnDisk()
        StrLastSeenVersion = StrWatchedVersion
    End Sub

    ''' <summary>
    ''' Reloads the open graphic if another program changed it
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub TmrWatch_Tick(sender As Object, e As EventArgs) Handles TmrWatch.Tick

        ' Not while another window is open
        If Cfg_Editor_AutoReload = 0 Or BlnTaskRunning = True Or Me.CanFocus = False Then
            Exit Sub
        End If

        Dim StrVersion As String = GetVersionOnDisk()

        ' Wait until the other program is ready
        If StrVersion = "" Or StrVersion = StrWatchedVersion Or StrVersion <> StrLastSeenVersion Then
            StrLastSeenVersion = StrVersion
            Exit Sub
        End If

        ' Only one attempt or question for each change
        StrWatchedVersion = StrVersion

        If EditorGraphic.HasUnsavedChanges() = True AndAlso
            MdlZTStudio.Confirm("Another program changed this graphic:" & vbCrLf & EditorGraphic.FileName & vbCrLf & vbCrLf & "Reload it? The changes made in ZT Studio will be lost.", "Reload graphic") = False Then
            Exit Sub
        End If

        MdlZTStudioUI.LoadGraphic(EditorGraphic.FileName, TbFrames.Value - 1)

    End Sub

End Class

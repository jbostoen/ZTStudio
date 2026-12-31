Imports System.IO
Imports System.Text.RegularExpressions



''' <summary>
''' Methods related to ZT Studio UI
''' </summary>

Module MdlZTStudioUI

    ''' <summary>
    ''' Set while the slider is updated by code. Prevents that the preview is updated twice.
    ''' </summary>
    Public BlnUpdatingSlider As Boolean = False

    ''' <summary>
    ''' Load graphic and show. If this fails, the current graphic stays open.
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    ''' <param name="IntFrameIndex">Frame to show</param>
    Sub LoadGraphic(StrFileName As String, Optional IntFrameIndex As Integer = 0)

        MdlZTStudio.Trace("MdlZTStudioUI", "LoadGraphic", "Loading " & StrFileName)

        If CanOpenGraphic(StrFileName) = False Then
            Exit Sub
        End If

        Dim ObjGraphic As New ClsGraphic(Nothing)

        Try
            ObjGraphic.Read(StrFileName)
        Catch ex As ZTStudioFileFormatException

            ' Do not try to open this graphic each time ZT Studio starts
            If StrFileName.Equals(Cfg_Path_RecentZT1, StringComparison.OrdinalIgnoreCase) = True Then
                Cfg_Path_RecentZT1 = Path.GetDirectoryName(StrFileName)
                MdlConfig.Write()
            End If

            MdlZTStudio.HandledError("MdlZTStudioUI", "LoadGraphic", MdlZTStudio.GetReason(ex), False, ex)
            Exit Sub

        End Try

        EditorGraphic = ObjGraphic
        EditorGraphic.ColorPalette.FillPaletteGrid(FrmMain.DgvPaletteMain)

        FrmMain.ssFileName.Text = Now.ToString("yyyy-MM-dd HH:mm:ss") & ": opened " & StrFileName
        FrmMain.WatchGraphic()

        MdlZTStudioUI.UpdatePreview(True, True, IntFrameIndex)

        ' Remember
        If Cfg_Path_RecentZT1 <> StrFileName Then
            Cfg_Path_RecentZT1 = StrFileName
            MdlConfig.Write()
        End If

        MdlZTStudioUI.SelectInExplorerPane(StrFileName)

    End Sub

    ''' <summary>
    ''' Checks whether a file could be a ZT1 Graphic which can be opened. If not, the user is informed.
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    Public Function CanOpenGraphic(StrFileName As String) As Boolean

        If File.Exists(StrFileName) = False Then

            MdlZTStudio.HandledError("MdlZTStudioUI", "CanOpenGraphic", "File does not exist: " & StrFileName)
            Return False

        ElseIf Path.GetExtension(StrFileName) <> vbNullString Then

            Dim StrErrorMessage As String = "" &
                "You selected a file with the extension '" & Path.GetExtension(StrFileName) & "'." & vbCrLf &
                "ZT Studio expects you to select a ZT1 Graphic file, which shouldn't have a file extension."

            MdlZTStudio.HandledError("MdlZTStudioUI", "CanOpenGraphic", StrErrorMessage)
            Return False

        ElseIf StrFileName.StartsWith(Cfg_Path_Root.TrimEnd("\"c) & "\", StringComparison.OrdinalIgnoreCase) = False Then

            Dim StrErrorMessage As String = "" &
                "Only select a file in the root directory, which is currently:" & vbCrLf &
                Cfg_Path_Root & vbCrLf & vbCrLf &
                "Would you like to change the root directory?"

            If MdlZTStudio.Confirm(StrErrorMessage, "ZT1 Graphic not within root folder") = True Then

                ' Allow user to quickly change settings -> root directory
                FrmSettings.ShowDialog()

            End If

            Return False

        End If

        Return True

    End Function

    ''' <summary>
    ''' Path relative to the root folder. This is also the name of the node in the Explorer Pane.
    ''' </summary>
    Private Function GetRelativePath(StrFileName As String) As String

        Dim StrRoot As String = Cfg_Path_Root.TrimEnd("\"c) & "\"
        Return If(StrFileName.StartsWith(StrRoot, StringComparison.OrdinalIgnoreCase), StrFileName.Substring(StrRoot.Length), StrFileName)

    End Function

    ''' <summary>
    ''' Select in Explorer Pane (if not the case yet)
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    ''' <returns>Boolean. False if the file is not in the Explorer Pane.</returns>
    Public Function SelectInExplorerPane(StrFileName As String) As Boolean

        Dim ArrNodes As TreeNode() = FrmMain.TVExplorer.Nodes.Find(GetRelativePath(StrFileName), True)

        If ArrNodes.Length = 0 Then
            Return False
        End If

        If FrmMain.TVExplorer.SelectedNode IsNot ArrNodes(0) Then
            FrmMain.TVExplorer.SelectedNode = ArrNodes(0)
        End If
        Return True

    End Function


    ''' <summary>
    ''' <para>
    '''     Updates info in main window.
    ''' </para>
    ''' <para>
    '''     Updates shown info such as animation speed, number of frames, current frame, ...
    ''' </para>
    ''' <para>
    '''     Enables/disables certain controls (for example, button to render background frame)
    ''' </para>
    ''' </summary>
    ''' <param name="StrReason"></param>
    Sub UpdateGUI(StrReason As String)

        ' Displays updated info.
        ' 20190816: note: before today, it relied on .indexOf(), which might return incorrect results if there are similar frames. Now intFrameIndex is added and required.

        MdlZTStudio.Trace("MdlZTStudioUI", "UpdateGUI", "Reason: " & StrReason & ". Non-background frames: " & (EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame) & " - background frame: " & EditorGraphic.HasBackgroundFrame.ToString())

        Dim IntFrameIndex As Integer = FrmMain.TbFrames.Value - 1


        With FrmMain

            .TstZT1_AnimSpeed.Text = EditorGraphic.AnimationSpeed
            .UpdateAnimationInterval()

            ' == Graphic
            .TsbGraphic_ExtraFrame.Enabled = (EditorGraphic.Frames.Count > 1) ' Background frame can only be enabled if there's more than one frame
            .TsbGraphic_ExtraFrame.Checked = (EditorGraphic.HasBackgroundFrame = 1) ' Is background frame enabled for this graphic? Then toggle button.

            ' == Frame
            .TsbFrame_Delete.Enabled = (EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame > 1)
            .TsbFrame_ExportPNG.Enabled = False

            If IsNothing(EditorFrame) = False Then
                If EditorFrame.CoreImageBytes.Length > 0 Then
                    .TsbFrame_ExportPNG.Enabled = True
                End If
            End If

            .TsbFrame_ImportPNG.Enabled = (EditorGraphic.Frames.Count > 0)

            .TsbFrame_OffsetDown.Enabled = (EditorGraphic.Frames.Count > 0)
            .TsbFrame_OffsetUp.Enabled = (EditorGraphic.Frames.Count > 0)
            .TsbFrame_OffsetLeft.Enabled = (EditorGraphic.Frames.Count > 0)
            .TsbFrame_OffsetRight.Enabled = (EditorGraphic.Frames.Count > 0)

            .TsbFrame_IndexIncrease.Enabled = (EditorGraphic.Frames.Count > 1 And IntFrameIndex < (EditorGraphic.Frames.Count - 1 - EditorGraphic.HasBackgroundFrame))
            .TsbFrame_IndexDecrease.Enabled = (EditorGraphic.Frames.Count > 1 And IntFrameIndex > 0)

            .PicBox.BackColor = Cfg_grid_BackGroundColor


        End With

        ' Add time indication
        FrmMain.LblAnimTime.Text = ((EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame) * EditorGraphic.AnimationSpeed) & " ms "
        FrmMain.LblFrames.Text = (EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame) & " frames. "

    End Sub

    ''' <summary>
    ''' Updates explorer pane
    ''' </summary>
    Sub UpdateExplorerPane()

        MdlZTStudio.Trace("MdlZTStudio", "UpdateExplorerPane", "Updating Explorer pane")

        Dim TVExplorer As TreeView = FrmMain.TVExplorer

        Try

            ' This method can run more than once per session (e.g. after changing the root path in
            ' Settings) - remember whatever ImageList TVExplorer already has, so it can be disposed
            ' below once replaced, instead of leaking it (and its embedded Image handles).
            Dim ObjOldImageList As ImageList = TVExplorer.ImageList

            Dim ObjImageList = New ImageList
            Dim LstRootNodes As New Generic.List(Of TreeNode)

            ' Maps a directory's relative path (ObjNode.Name) to its TreeNode, populated as each
            ' directory node is created below.
            Dim DictNodesByPath As New Dictionary(Of String, TreeNode)

            ObjImageList.Images.Add(My.Resources.icon_ZT1_Graphic)
            ObjImageList.Images.Add(My.Resources.icon_folder)
            ObjImageList.Images.Add(My.Resources.icon_file)
            ObjImageList.Images.Add(My.Resources.icon_ZT1_palette)
            TVExplorer.ImageList = ObjImageList

            If IsNothing(ObjOldImageList) = False Then
                ObjOldImageList.Dispose()
            End If

            ' The nodes are only added to the TreeView once all of them exist. This is a lot faster.
            Dim StrRoot As String = Cfg_Path_Root.TrimEnd("\"c)

            ' BlnPreserveOrder:=True, since subdirectories need to appear in the TreeView in the
            ' same order Directory.GetDirectories() returns them (typically alphabetical) - see
            ' MdlBatch.EnumerateDirectoriesRecursive (issue #63).
            For Each StrDirectoryName As String In MdlBatch.EnumerateDirectoriesRecursive(StrRoot, BlnPreserveOrder:=True)

                If StrDirectoryName = StrRoot Then
                    Continue For
                End If

                Dim StrRelativePath As String = GetRelativePath(StrDirectoryName)
                Dim ObjNode As New TreeNode(Path.GetFileName(StrDirectoryName), 1, 1) With {.Name = StrRelativePath}
                Dim ObjParentNode As TreeNode = Nothing

                If DictNodesByPath.TryGetValue(Path.GetDirectoryName(StrRelativePath), ObjParentNode) = True Then
                    ObjParentNode.Nodes.Add(ObjNode)
                Else
                    LstRootNodes.Add(ObjNode)
                End If

                DictNodesByPath(StrRelativePath) = ObjNode

                For Each StrFileName As String In Directory.GetFiles(StrDirectoryName)

                    Dim StrName As String = Path.GetFileName(StrFileName)

                    ' Guess if it's a graphic or not
                    Dim IntImage As Integer = 2
                    If Regex.IsMatch(StrName, "^[0-9A-Za-z_-]+$") = True Then
                        IntImage = 0
                    ElseIf Path.GetExtension(StrName).ToLower() = ".pal" Then
                        IntImage = 3
                    End If

                    ObjNode.Nodes.Add(New TreeNode(StrName, IntImage, IntImage) With {.Name = StrRelativePath & "\" & StrName})

                Next

            Next

            TVExplorer.BeginUpdate()
            Try
                TVExplorer.Nodes.Clear()
                TVExplorer.Nodes.AddRange(LstRootNodes.ToArray())
            Finally
                TVExplorer.EndUpdate()
            End Try

        Catch ex As Exception
            MdlZTStudio.UnhandledError("MdlZTStudioUI", "UpdateExplorerPane", ex, True)
        End Try

    End Sub

    ''' <summary>
    ''' Updates shown info such as number of frames, current frame, ...
    ''' </summary>
    ''' <param name="StrReason"></param>
    Sub UpdateFrameInfo(StrReason As String)

        MdlZTStudio.Trace("MdlZTStudioUI", "UpdateFrameInfo", "Reason: " & StrReason & ". Non-background frames: " & (EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame) & " - background frame: " & EditorGraphic.HasBackgroundFrame.ToString())

        Dim IntFrames As Integer = EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame

        With FrmMain

            ' Changing the maximum can change the value too
            BlnUpdatingSlider = True
            .TbFrames.Minimum = 1
            .TbFrames.Maximum = Math.Max(1, IntFrames)
            BlnUpdatingSlider = False

            ' NOT using a 0-based frame index visual indication, to avoid confusing
            .TslFrame_Index.Text = If(IntFrames < 1, "-", .TbFrames.Value & " / " & IntFrames)

            If IsNothing(EditorFrame) Then
                .TstOffsetX.Text = "0"
                .TstOffsetY.Text = "0"
            Else
                .TstOffsetX.Text = EditorFrame.OffsetX
                .TstOffsetY.Text = EditorFrame.OffsetY
            End If

            .UpdateAnimationInterval()

        End With

    End Sub

    ''' <summary>
    ''' Shows a frame and updates all sort of info.
    ''' </summary>
    ''' <param name="BlnUpdateFrameInfo">Boolean. Update frame info.</param>
    ''' <param name="BlnUpdateUI">Boolean. Update UI (buttons), animation speed, file list...).</param>
    ''' <param name="IntIndexFrameNumber">Optional frame index number. Defaults to value of slider in main window. The closest one is used if it does not exist.</param>
    Public Sub UpdatePreview(BlnUpdateFrameInfo As Boolean, BlnUpdateUI As Boolean, Optional IntIndexFrameNumber As Integer = -1)

        ' The background frame can not be selected
        Dim IntFrames As Integer = EditorGraphic.Frames.Count - EditorGraphic.HasBackgroundFrame

        ' Can't update if there are no frames.
        If IntFrames < 1 Then
            FrmMain.LblAnimTime.Text = "0 ms"
            FrmMain.LblFrames.Text = "0 frames."
            Exit Sub
        End If

        ' Shortcut. If no index number for the frame was specified, assume the currently visible frame needs to be updated.
        If IntIndexFrameNumber = -1 Then
            IntIndexFrameNumber = FrmMain.TbFrames.Value - 1
        End If
        IntIndexFrameNumber = Math.Max(0, Math.Min(IntFrames - 1, IntIndexFrameNumber))

        EditorFrame = EditorGraphic.Frames(IntIndexFrameNumber)

        BlnUpdatingSlider = True
        FrmMain.TbFrames.Maximum = IntFrames
        FrmMain.TbFrames.Value = IntIndexFrameNumber + 1
        BlnUpdatingSlider = False

        ' Rendering might also set the offsets, so do this before showing them.
        ' A new frame without image only shows the grid.
        FrmMain.ShowPreview(EditorFrame.GetImage(True))

        ' 20190816: some aspects weren't managed properly, for instance when toggling extra frame or adding/removing frames.
        ' Previous/next frame; current And max value of progress bar, ...
        ' Update preview is called from lots of places, so this may be a bit of an overkill, but better safe.
        If BlnUpdateFrameInfo = True Then
            MdlZTStudioUI.UpdateFrameInfo("MdlZTStudioUI_UpdatePreview()")
        End If

        If BlnUpdateUI = True Then
            MdlZTStudioUI.UpdateGUI("MdlZTStudioUI_UpdatePreview()")
        End If

    End Sub


    ''' <summary>
    ''' Shows tooltip when hovering above element
    ''' </summary>
    ''' <param name="ObjControl">Control which owns this tooltip</param>
    ''' <param name="StrMessage">Message</param>
    Sub ShowToolTip(ObjControl As Control, StrMessage As String)

        FrmSettings.LblHelpTopic.Text = ObjControl.Text
        FrmSettings.LblHelp.Text = StrMessage

    End Sub

End Module

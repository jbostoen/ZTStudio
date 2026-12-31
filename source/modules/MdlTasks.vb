Option Explicit On

Imports System.Collections.Concurrent
Imports System.IO
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks

''' <summary>
''' Tasks which read and write files: conversions, saving, moving graphics.
''' These methods do not show windows. They raise errors or return a result, so they can be used in the main window,
''' in the background and from the command line.
''' </summary>
Module MdlTasks

    ''' <summary>
    ''' Extension of the text file with details about exported PNG files
    ''' </summary>
    Public Const StrInfoExtension As String = ".nfo"

    ''' <summary>
    ''' Task to convert a ZT1 Graphic file to one or more PNG files.
    ''' </summary>
    ''' <param name="StrSourceFileName">Filename of ZT1 Graphic</param>
    ''' <returns>File name of the color palette of this graphic</returns>
    ''' <remarks>
    ''' Source files are not deleted here. The color palette could be shared with other graphics.
    ''' </remarks>
    Public Function ConvertFileZT1ToPNG(StrSourceFileName As String) As String

        Dim ObjGraphic As New ClsGraphic(Nothing)
        ObjGraphic.Read(StrSourceFileName)

        ' Determine all file names first, so nothing is written if one of them already exists.
        Dim LstFiles As New Generic.List(Of String)
        For IntFrame As Integer = 0 To ObjGraphic.Frames.Count - 1

            If ObjGraphic.HasBackgroundFrame = 1 And IntFrame = ObjGraphic.Frames.Count - 1 Then

                ' The background frame is either rendered in every other frame, or exported as <graphicname>_extra.png
                If Cfg_Export_PNG_RenderBGFrame = 0 Then
                    LstFiles.Add(StrSourceFileName & Cfg_Convert_FileNameDelimiter & "extra.png")
                End If

            Else
                LstFiles.Add(StrSourceFileName & Cfg_Convert_FileNameDelimiter & (IntFrame + Cfg_Convert_StartIndex).ToString("0000") & ".png")
            End If

        Next

        If Cfg_Convert_Overwrite = 0 Then
            Dim StrExisting As String = LstFiles.Find(Function(f) File.Exists(f))
            If StrExisting <> vbNullString Then
                Throw New IOException("'" & Path.GetFileName(StrExisting) & "' already exists, and the settings do not allow to overwrite files.")
            End If
        End If

        ' If all images have the same size, it only needs to be determined once.
        Dim ObjSharedLayout As ClsCanvasLayout = Nothing
        If Cfg_Export_PNG_CanvasSize = 1 Then
            ObjSharedLayout = ObjGraphic.Frames(0).GetExportLayout()
        End If

        Dim ObjInfo As New ClsGraphicInfo With {
            .AnimationSpeed = ObjGraphic.AnimationSpeed,
            .PaletteName = ObjGraphic.GetPaletteName(),
            .ShadowFormat = ObjGraphic.Frames.All(Function(f) f.IsShadowFormat)
        }

        For IntFrame As Integer = 0 To LstFiles.Count - 1

            Dim ObjFrame As ClsFrame = ObjGraphic.Frames(IntFrame)
            Dim ObjLayout As ClsCanvasLayout = If(ObjSharedLayout, ObjFrame.GetExportLayout())

            ObjFrame.SavePNG(LstFiles(IntFrame), ObjLayout)
            ObjInfo.Frames(Path.GetFileName(LstFiles(IntFrame))) = New ClsFrameInfo With {.Layout = ObjLayout, .MysteryBytes = ObjFrame.MysteryBytes}

        Next

        Dim StrInfoFileName As String = StrSourceFileName & StrInfoExtension
        If Cfg_Export_PNG_WriteInfo = 1 Then
            ObjInfo.Write(StrInfoFileName)
        ElseIf ClsGraphicInfo.IsInfoFile(StrInfoFileName) = True Then
            ' The details of an earlier export are not right for these PNG files
            File.Delete(StrInfoFileName)
        End If

        Return ObjGraphic.ColorPalette.FileName

    End Function

    ''' <summary>
    ''' Task to convert one or more PNG files to one ZT1 Graphic
    ''' </summary>
    ''' <param name="StrDestinationFileName">File name of the ZT1 Graphic, for example objects\bamboo\idle\NE for NE_0000.png, NE_0001.png...</param>
    Public Sub ConvertFilePNGToZT1(StrDestinationFileName As String)

        Dim StrFolder As String = Path.GetDirectoryName(StrDestinationFileName)
        Dim ObjSet As ClsPngSet = Nothing

        If ClsPngSet.Find(StrFolder).TryGetValue(Path.GetFileName(StrDestinationFileName).ToLower(), ObjSet) = False Then
            Throw New FileNotFoundException("There are no PNG files for '" & StrDestinationFileName & "'. The first one should be '" & Path.GetFileName(StrDestinationFileName) & Cfg_Convert_FileNameDelimiter & Cfg_Convert_StartIndex.ToString("0000") & ".png'.")
        End If

        If Cfg_Convert_Overwrite = 0 AndAlso File.Exists(StrDestinationFileName) = True Then
            Throw New IOException("'" & StrDestinationFileName & "' already exists, and the settings do not allow to overwrite files.")
        End If

        ' A single graphic does not use the palette of the animal or object, only one which is in the same folder.
        ConvertPngSet(ObjSet, False)

        If Cfg_Export_ZT1_Ani = 1 Then
            Dim ObjAniFile As New ClsAniFile(ClsAniFile.GetFileName(StrFolder))
            ObjAniFile.CreateAniConfig()
        End If

    End Sub

    ''' <summary>
    ''' Converts one set of PNG files to a ZT1 Graphic
    ''' </summary>
    ''' <param name="ObjSet">PNG files</param>
    ''' <param name="BlnSearchParents">Also search for a shared color palette in the parent folders</param>
    Private Sub ConvertPngSet(ObjSet As ClsPngSet, BlnSearchParents As Boolean)

        ' Convert to lower (force similar filenames everywhere)
        Dim StrDestinationFileName As String = ObjSet.GraphicFileName.ToLower()
        Dim LstFiles As Generic.List(Of String) = ObjSet.GetFiles()
        Dim ObjInfo As ClsGraphicInfo = ClsGraphicInfo.Read(ObjSet.InfoFileName)
        Dim ObjGraphic As New ClsGraphic(Nothing)

        If ObjSet.BackgroundFrame <> vbNullString Then
            ObjGraphic.HasBackgroundFrame = 1
        End If

        If IsNothing(ObjInfo) = False Then
            ObjGraphic.AnimationSpeed = ObjInfo.AnimationSpeed
        End If

        If Cfg_Convert_SharedPalette = 1 Then
            LoadSharedPalette(ObjGraphic.ColorPalette, StrDestinationFileName, BlnSearchParents, ObjInfo)
        End If

        For Each StrFileName As String In LstFiles

            Dim ObjFrame As New ClsFrame(ObjGraphic)
            Dim ObjFrameInfo As ClsFrameInfo = Nothing

            If IsNothing(ObjInfo) = False Then
                ObjInfo.Frames.TryGetValue(Path.GetFileName(StrFileName), ObjFrameInfo)
            End If

            ' Not using HandledError: the file name is important, since a graphic can have a lot of frames
            Try
                ObjFrame.LoadPNG(StrFileName, ObjFrameInfo)
            Catch ex As Exception
                Throw New InvalidDataException("'" & Path.GetFileName(StrFileName) & "': " & MdlZTStudio.GetReason(ex), ex)
            End Try

            ObjGraphic.Frames.Add(ObjFrame, False)

        Next

        If IsNothing(ObjInfo) = False AndAlso ObjInfo.ShadowFormat = True AndAlso ObjGraphic.CanUseShadowFormat() = True Then
            ObjGraphic.SetShadowFormat(True)
        End If

        ObjGraphic.Write(StrDestinationFileName)

    End Sub

    ''' <summary>
    ''' <para>Searches for a color palette which is shared by more than one graphic. If there is one, it's loaded.</para>
    ''' <para>
    '''     To make it a bit more simple for the users of ZT Studio and to allow for easier recoloring
    '''     (for example: lighter graphics of Red Panda will be used for the female), the palette can be stored at different levels.
    '''     The closest one is used:
    ''' </para>
    ''' <para>- in the same folder as the graphic (animals/redpanda/m/walk - walk.pal) - in case this animation uses colors not used anywhere else.</para>
    ''' <para>- in the folder one level up (animals/redpanda/m - m.pal) - in case a palette is shared for the gender (male, female, young)</para>
    ''' <para>- in the folder two levels up (animals/redpanda - redpanda.pal) - in case a palette is shared for (most of) the animal</para>
    ''' <para>- in the folder three levels up</para>
    ''' <para>This method should also work just fine for objects.</para>
    ''' </summary>
    ''' <param name="ObjPalette">Color palette which receives the colors</param>
    ''' <param name="StrGraphicFileName">File name of the graphic which will use the palette</param>
    ''' <param name="BlnSearchParents">Search in the parent folders too</param>
    ''' <param name="ObjInfo">Details from when the PNG files were exported, or Nothing</param>
    Private Sub LoadSharedPalette(ObjPalette As ClsPalette, StrGraphicFileName As String, BlnSearchParents As Boolean, ObjInfo As ClsGraphicInfo)

        Dim StrRoot As String = Cfg_Path_Root.TrimEnd("\"c) & "\"

        ' The original palette, if known
        If IsNothing(ObjInfo) = False AndAlso ObjInfo.PaletteName <> "" Then

            Dim StrOriginalPalette As String = Path.GetFullPath(StrRoot & ObjInfo.PaletteName)

            If StrOriginalPalette.StartsWith(StrRoot, StringComparison.OrdinalIgnoreCase) = True AndAlso Directory.Exists(Path.GetDirectoryName(StrOriginalPalette)) = True Then
                If File.Exists(StrOriginalPalette) = True Then
                    ObjPalette.ReadPal(StrOriginalPalette)
                Else
                    ' It will be created with the colors of this graphic
                    ObjPalette.FileName = StrOriginalPalette
                End If
                Exit Sub
            End If

        End If

        Dim StrFolder As String = Path.GetDirectoryName(StrGraphicFileName)

        For IntLevel As Integer = 0 To If(BlnSearchParents, 3, 0)

            If IsNothing(StrFolder) = True OrElse (StrFolder & "\").StartsWith(StrRoot, StringComparison.OrdinalIgnoreCase) = False Then
                Exit For
            End If

            Dim StrPalette As String = StrFolder & "\" & Path.GetFileName(StrFolder)

            ' A graphic can have the same name as its folder. In that case, it's the palette of only that graphic.
            If StrPalette.Equals(StrGraphicFileName, StringComparison.OrdinalIgnoreCase) = False Then

                ' Palette of certain type (file extension) gets priority over another one: .pal (ZT1 Color Palette) > .gpl (GIMP Palette) > .png
                If File.Exists(StrPalette & ".pal") = True Then
                    ObjPalette.ReadPal(StrPalette & ".pal")
                    Exit Sub
                ElseIf File.Exists(StrPalette & ".gpl") = True Then
                    ObjPalette.ImportFromGIMPPalette(StrPalette & ".gpl")
                    ObjPalette.WritePal(StrPalette & ".pal", True)
                    Exit Sub
                ElseIf File.Exists(StrPalette & ".png") = True Then
                    ObjPalette.ImportFromPNG(StrPalette & ".png")
                    ObjPalette.WritePal(StrPalette & ".pal", True)
                    Exit Sub
                End If

            End If

            StrFolder = Path.GetDirectoryName(StrFolder)

        Next

        MdlZTStudio.Trace("MdlTasks", "LoadSharedPalette", "No shared palette found for " & StrGraphicFileName)

    End Sub

    ''' <summary>
    ''' Task to convert a whole set of folders containing ZT1 Graphics to PNG sets
    ''' </summary>
    ''' <param name="StrPath">Path to search recursively for ZT1 Graphics</param>
    ''' <param name="ObjProgress">Receives the progress as a percentage</param>
    ''' <param name="ObjCancellationToken">Token which allows cancelling the batch between files</param>
    Public Function ConvertFolderZT1ToPNG(StrPath As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)
        Return MdlBatch.RunInBackground(Function() ConvertFolderZT1ToPNGCore(StrPath, ObjProgress, ObjCancellationToken))
    End Function

    ''' <summary>
    ''' Contains the actual conversion logic for <see cref="ConvertFolderZT1ToPNG"/>.
    ''' </summary>
    Private Function ConvertFolderZT1ToPNGCore(StrPath As String, ObjProgress As IProgress(Of Integer), ObjCancellationToken As CancellationToken) As ClsBatchResult

        Dim ObjResult As New ClsBatchResult("Convert ZT1 Graphics to PNG files")
        Dim LstGraphics As Generic.List(Of String) = MdlBatch.FindGraphics(StrPath, ObjResult)
        Dim LstPalettes As New ConcurrentBag(Of String)

        ' The background graphic is used by all threads, so render it first
        If EditorBgGraphic.Frames.Count > 0 Then
            EditorBgGraphic.Frames(0).GetCoreImageBitmap()
        End If

        MdlBatch.Run(ObjResult, LstGraphics, Function(f) f,
            Function(StrFileName As String) As String
                LstPalettes.Add(ConvertFileZT1ToPNG(StrFileName))
                Return Nothing
            End Function,
            True, ObjProgress, ObjCancellationToken)

        ' Clean up original ZT1 Graphic files? (includes palette, does not include .ani file for now!)
        ' Only of graphics which were converted. Palettes can be shared, so they are kept if a graphic still needs them.
        If Cfg_Convert_DeleteOriginal = 1 And ObjResult.Cancelled = False Then

            Dim BlnAllConverted As Boolean = (ObjResult.Failed.Count = 0)
            MdlBatch.DeleteFiles(ObjResult.Succeeded.ToArray(), ObjResult)

            If BlnAllConverted = True Then
                Dim StrFolder As String = Path.GetFullPath(StrPath).TrimEnd("\"c) & "\"
                MdlBatch.DeleteFiles(LstPalettes.Select(Function(f) Path.GetFullPath(f)).Distinct(StringComparer.OrdinalIgnoreCase).Where(Function(f) f.StartsWith(StrFolder, StringComparison.OrdinalIgnoreCase)).ToArray(), ObjResult)
            Else
                ObjResult.AddMessage("The color palettes were not deleted, because some graphics still need them.")
            End If

        End If

        Return ObjResult

    End Function

    ''' <summary>
    ''' Task to convert files in a folder (recursively) from PNG sets to ZT1 Graphics
    ''' </summary>
    ''' <param name="StrPath">Folder (recursive) containing PNG sets</param>
    ''' <param name="ObjProgress">Receives the progress as a percentage</param>
    ''' <param name="ObjCancellationToken">Token which allows cancelling the batch between files</param>
    Public Function ConvertFolderPNGToZT1(StrPath As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)
        Return MdlBatch.RunInBackground(Function() ConvertFolderPNGToZT1Core(StrPath, ObjProgress, ObjCancellationToken))
    End Function

    ''' <summary>
    ''' Contains the actual conversion logic for <see cref="ConvertFolderPNGToZT1"/>.
    ''' </summary>
    Private Function ConvertFolderPNGToZT1Core(StrPath As String, ObjProgress As IProgress(Of Integer), ObjCancellationToken As CancellationToken) As ClsBatchResult

        Dim ObjResult As New ClsBatchResult("Convert PNG files to ZT1 Graphics")
        Dim LstSets As New Generic.List(Of ClsPngSet)
        Dim SetSingleViews As New HashSet(Of ClsPngSet)

        For Each StrFolder As String In MdlBatch.EnumerateDirectoriesRecursive(StrPath, True)

            Dim LstUnused As New Generic.List(Of String)
            Dim DictSets As Dictionary(Of String, ClsPngSet) = ClsPngSet.Find(StrFolder, LstUnused)

            For Each StrFileName As String In LstUnused
                ' A shared palette has the same name as its folder
                If Path.GetFileNameWithoutExtension(StrFileName).Equals(Path.GetFileName(StrFolder), StringComparison.OrdinalIgnoreCase) = False Then
                    ObjResult.AddSkipped(StrFileName, "The name does not follow the pattern '<view>" & Cfg_Convert_FileNameDelimiter & "0000.png'.")
                End If
            Next

            If DictSets.Count = 0 Then
                Continue For
            End If

            ' Just a warning, so users don't accidentally have "sitscratch" as animation name. The game expects short names.
            Dim StrName As String = Path.GetFileName(StrFolder)
            If StrFolder <> StrPath AndAlso (StrName.Length > 8 Or Regex.IsMatch(StrName, "^[a-zA-Z0-9_-]+$") = False) Then
                ObjResult.AddMessage("Warning: the game might not find the graphics in '" & StrFolder & "'. A folder name should have at most 8 characters: letters, numbers, - or _.")
            End If

            LstSets.AddRange(DictSets.Values)

            ' The current graphic should not be the only view (icon etc) in this folder.
            ' An icon is NOT animated and often contains very different colors (plaque, icon in menu) than the actual animations.
            ' It should not use the palette of the animal or object.
            If DictSets.Count = 1 Then
                SetSingleViews.Add(DictSets.Values.First())
            End If

        Next

        Dim LstConverted As New Generic.List(Of ClsPngSet)

        ' Not in parallel: graphics can add colors to a shared palette
        MdlBatch.Run(ObjResult, LstSets, Function(s) s.GraphicFileName,
            Function(ObjSet As ClsPngSet) As String

                If Cfg_Convert_Overwrite = 0 AndAlso File.Exists(ObjSet.GraphicFileName) = True Then
                    Return "The graphic already exists, and the settings do not allow to overwrite files."
                End If

                ConvertPngSet(ObjSet, SetSingleViews.Contains(ObjSet) = False)
                LstConverted.Add(ObjSet)
                Return Nothing

            End Function,
            False, ObjProgress, ObjCancellationToken)

        If ObjResult.Cancelled = False Then

            MdlBatch.WriteAniFiles(LstConverted.Select(Function(s) Path.GetDirectoryName(s.GraphicFileName)), ObjResult)

            ' Do a clean up of the files which were converted, if this setting is enabled
            If Cfg_Convert_DeleteOriginal = 1 Then
                For Each ObjSet As ClsPngSet In LstConverted
                    MdlBatch.DeleteFiles(ObjSet.GetFiles(), ObjResult)
                    If ClsGraphicInfo.IsInfoFile(ObjSet.InfoFileName) = True Then
                        MdlBatch.DeleteFiles({ObjSet.InfoFileName}, ObjResult)
                    End If
                Next
            End If

        End If

        Return ObjResult

    End Function

    ''' <summary>
    ''' Saves the main graphic as a ZT1 Graphic file (simple, using UI)
    ''' Saves as the specified filename.
    ''' </summary>
    ''' <param name="StrFileName">Filename</param>
    Sub SaveGraphic(StrFileName As String)

        Dim StrOriginalPalette As String = EditorGraphic.ColorPalette.FileName

        ' 20150624. Assume having <filename>.pal here.
        ' This was done to avoid issues with shared color palettes, if users are NOT familiar with them.
        ' Pro users can enable the setting to keep using a shared palette. This is only possible if its colors did not change:
        ' other graphics use it too.
        If Cfg_Editor_KeepSharedPalette = 0 OrElse CanKeepPalette(EditorGraphic) = False Then
            EditorGraphic.ColorPalette.FileName = StrFileName.ToLower() & ".pal"
        End If

        Try
            EditorGraphic.Write(StrFileName, True)
        Catch ex As Exception
            EditorGraphic.ColorPalette.FileName = StrOriginalPalette
            Throw
        End Try

        FrmMain.ssFileName.Text = Now.ToString("yyyy-MM-dd HH:mm:ss") & ": saved " & StrFileName

        If Cfg_Export_ZT1_Ani = 1 Then
            Dim ObjAniFile As New ClsAniFile(ClsAniFile.GetFileName(Path.GetDirectoryName(StrFileName)))
            Try
                ObjAniFile.CreateAniConfig()
            Catch ex As Exception
                Throw New IOException("The graphic was saved, but '" & ObjAniFile.FileName & "' could not be created: " & MdlZTStudio.GetReason(ex), ex)
            End Try
        End If

    End Sub

    ''' <summary>
    ''' Whether the colors in the .pal file are the same as those in the graphic. New colors at the end do not matter.
    ''' </summary>
    Private Function CanKeepPalette(ObjGraphic As ClsGraphic) As Boolean

        Dim ObjPalette As ClsPalette = ObjGraphic.ColorPalette

        If ObjPalette.FileName = vbNullString OrElse File.Exists(ObjPalette.FileName) = False Then
            Return False
        End If

        Dim ObjSavedPalette As New ClsPalette(Nothing)
        ObjSavedPalette.ReadPal(ObjPalette.FileName)

        If ObjSavedPalette.Colors.Count > ObjPalette.Colors.Count Then
            Return False
        End If

        ' Colors which were added by hand are not marked as such, but they need to be saved too
        For IntIndex As Integer = 0 To ObjSavedPalette.Colors.Count - 1
            If ObjSavedPalette.Colors(IntIndex).ToArgb() <> ObjPalette.Colors(IntIndex).ToArgb() Then
                Return False
            End If
        Next

        If ObjSavedPalette.Colors.Count < ObjPalette.Colors.Count And ObjPalette.HasAddedColors = False Then
            ObjPalette.WritePal(ObjPalette.FileName, True)
        End If

        Return True

    End Function

    ''' <summary>
    ''' Batch rotation fixes all animations in a selected folder.
    ''' This sub will find all ZT1 Graphics in the folder and adjust the offsets of each frame.
    '''
    ''' It's especially useful when importing frames from another program, such as Blender, and the user sees the animal should just be a bit more central (up/down).
    ''' </summary>
    ''' <param name="StrPath">Path to folder</param>
    ''' <param name="PntOffset">The offsets to apply</param>
    ''' <param name="ObjProgress">Receives the progress as a percentage</param>
    ''' <param name="ObjCancellationToken">Token which allows cancelling the batch between files</param>
    Public Function BatchOffsetFixFolderZT1(StrPath As String, PntOffset As Point, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)
        Return MdlBatch.RunInBackground(Function() BatchOffsetFixFolderZT1Core(StrPath, PntOffset, ObjProgress, ObjCancellationToken))
    End Function

    ''' <summary>
    ''' Contains the actual offset-fix logic for <see cref="BatchOffsetFixFolderZT1"/>.
    ''' </summary>
    Private Function BatchOffsetFixFolderZT1Core(StrPath As String, PntOffset As Point, ObjProgress As IProgress(Of Integer), ObjCancellationToken As CancellationToken) As ClsBatchResult

        Dim ObjResult As New ClsBatchResult("Batch offset fix")

        If PntOffset.IsEmpty = True Then
            Throw New InvalidOperationException("The offsets are 0, so there is nothing to change.")
        End If

        MdlBatch.Run(ObjResult, MdlBatch.FindGraphics(StrPath, ObjResult), Function(f) f,
            Function(StrFileName As String) As String
                MoveGraphic(StrFileName, PntOffset)
                Return Nothing
            End Function,
            True, ObjProgress, ObjCancellationToken)

        If ObjResult.Cancelled = True Then

            ' Do not leave a mix of moved and other graphics behind
            Dim PntOpposite As New Point(-PntOffset.X, -PntOffset.Y)
            Dim LstMoved As String() = ObjResult.Succeeded.ToArray()
            ObjResult.Succeeded.Clear()

            For Each StrFileName As String In LstMoved
                Try
                    MoveGraphic(StrFileName, PntOpposite)
                Catch ex As Exception
                    MdlZTStudio.LogError("MdlTasks", "BatchOffsetFixFolderZT1", "Could not restore " & StrFileName, ex)
                    ObjResult.AddFailure(StrFileName, "This graphic was changed and could not be restored: " & MdlZTStudio.GetReason(ex))
                End Try
            Next
            ObjResult.AddMessage("The graphics which were already changed have been restored.")

        Else
            MdlBatch.WriteAniFiles(ObjResult.Succeeded.Select(Function(f) Path.GetDirectoryName(f)), ObjResult)
        End If

        Return ObjResult

    End Function

    ''' <summary>
    ''' Changes the offsets of all frames in a ZT1 Graphic file. Nothing else changes in the file.
    ''' </summary>
    ''' <param name="StrFileName">File name of the graphic</param>
    ''' <param name="PntOffset">How much to change the offsets</param>
    Private Sub MoveGraphic(StrFileName As String, PntOffset As Point)

        Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)
        Dim ObjLayout As ClsGraphicLayout = MdlFormat.ParseGraphic(ArrBytes)

        For IntFrame As Integer = 0 To ObjLayout.FramePositions.Count - 1

            Dim IntPosition As Integer = ObjLayout.FramePositions(IntFrame)

            ' Frames without size have no position
            If (MdlFormat.ReadUInt16(ArrBytes, IntPosition) And &H7FFF) = 0 Or MdlFormat.ReadUInt16(ArrBytes, IntPosition + 2) = 0 Then
                Continue For
            End If

            Dim IntOffsetY As Integer = MdlFormat.ReadInt16(ArrBytes, IntPosition + 4) + PntOffset.Y
            Dim IntOffsetX As Integer = MdlFormat.ReadInt16(ArrBytes, IntPosition + 6) + PntOffset.X

            If MdlFormat.IsValidOffset(IntOffsetX) = False Or MdlFormat.IsValidOffset(IntOffsetY) = False Then
                Throw New InvalidDataException("Frame " & (IntFrame + 1) & " would get an invalid offset. The graphic did not change.")
            End If

            MdlFormat.WriteInt16(ArrBytes, IntPosition + 4, IntOffsetY)
            MdlFormat.WriteInt16(ArrBytes, IntPosition + 6, IntOffsetX)

        Next

        MdlFormat.WriteFile(StrFileName, ArrBytes)

    End Sub

    ''' <summary>
    ''' Changes all ZT1 Graphics in a folder, or a single one
    ''' </summary>
    ''' <param name="StrTitle">Title of the action</param>
    ''' <param name="StrPath">Folder (recursive) or file</param>
    ''' <param name="FnChange">Changes the graphic. Returns the reason if nothing changed, otherwise Nothing.</param>
    Private Function ChangeGraphics(StrTitle As String, StrPath As String, FnChange As Func(Of ClsGraphic, String), ObjProgress As IProgress(Of Integer), ObjCancellationToken As CancellationToken) As ClsBatchResult

        Dim ObjResult As New ClsBatchResult(StrTitle)
        Dim LstGraphics As Generic.List(Of String) = If(File.Exists(StrPath), New Generic.List(Of String) From {StrPath}, MdlBatch.FindGraphics(StrPath, ObjResult))

        ' Not in parallel: graphics can add colors to a shared palette
        MdlBatch.Run(ObjResult, LstGraphics, Function(f) f,
            Function(StrFileName As String) As String

                Dim ObjGraphic As New ClsGraphic(Nothing)
                ObjGraphic.Read(StrFileName)

                Dim StrSkipReason As String = FnChange(ObjGraphic)
                If StrSkipReason = vbNullString Then
                    ObjGraphic.Write(StrFileName)
                End If
                Return StrSkipReason

            End Function,
            False, ObjProgress, ObjCancellationToken)

        If ObjResult.Cancelled = False Then
            MdlBatch.WriteAniFiles(ObjResult.Succeeded.Select(Function(f) Path.GetDirectoryName(f)), ObjResult)
        End If

        Return ObjResult

    End Function

    ''' <summary>
    ''' Makes ZT1 Graphics smaller without changing how they look
    ''' </summary>
    ''' <param name="StrPath">Folder (recursive) or file</param>
    Public Function OptimizeGraphics(StrPath As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()

                Dim LngSaved As Long = 0

                Dim ObjResult As ClsBatchResult = ChangeGraphics("Optimize graphics", StrPath,
                    Function(ObjGraphic As ClsGraphic) As String
                        Dim IntSaved As Integer = ObjGraphic.Optimize(UsesBackgroundFrames(ObjGraphic.FileName))
                        LngSaved += IntSaved
                        Return If(IntSaved > 0, Nothing, "Already as small as possible.")
                    End Function,
                    ObjProgress, ObjCancellationToken)

                ObjResult.AddMessage("Saved " & (LngSaved / 1024).ToString("#,0.0") & " KB.")
                Return ObjResult

            End Function)

    End Function

    ''' <summary>
    ''' Whether the game expects background frames for this kind of graphic. In the original game, only objects have one.
    ''' </summary>
    ''' <param name="StrFileName">File name of the graphic</param>
    Public Function UsesBackgroundFrames(StrFileName As String) As Boolean
        Return StrFileName.StartsWith(Cfg_Path_Root.TrimEnd("\"c) & "\objects\", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>
    ''' Uses the compressed shadow format of Marine Mania for all graphics which only contain black pixels
    ''' </summary>
    ''' <param name="StrPath">Folder (recursive) or file</param>
    Public Function ConvertToShadowFormat(StrPath As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()
                Return ChangeGraphics("Convert to shadow format", StrPath,
                    Function(ObjGraphic As ClsGraphic) As String

                        If ObjGraphic.Frames.All(Function(f) f.IsShadowFormat) = True Then
                            Return "Already uses the shadow format."
                        ElseIf ObjGraphic.CanUseShadowFormat() = False Then
                            Return "Contains other colors than black."
                        End If

                        ObjGraphic.SetShadowFormat(True)
                        Return Nothing

                    End Function,
                    ObjProgress, ObjCancellationToken)
            End Function)

    End Function

End Module

Imports System.IO
Imports System.Threading

''' <summary>
''' Groups batch operations
''' </summary>
Module MdlBatch

    ''' <summary>
    ''' Recursively enumerates every directory under StrRoot (StrRoot itself included first), lazily,
    ''' depth-first. Extracted so the same Stack(Of String)-based walk isn't duplicated (see issue #63).
    ''' </summary>
    ''' <param name="StrRoot">Root directory to start from.</param>
    ''' <param name="BlnPreserveOrder">
    ''' If True, each directory's subdirectories are visited in the order Directory.GetDirectories()
    ''' returns them (typically alphabetical) - needed by callers that display results to the user
    ''' (e.g. building a TreeView). If False (the default), visitation order isn't guaranteed to
    ''' match that; every directory is still visited exactly once, which is all that matters for
    ''' callers that don't care about order (e.g. hashing every file, or writing a .ani per folder).
    ''' </param>
    Public Iterator Function EnumerateDirectoriesRecursive(StrRoot As String, Optional BlnPreserveOrder As Boolean = False) As IEnumerable(Of String)

        Dim StackDirectories As New Stack(Of String)
        StackDirectories.Push(StrRoot)

        Do While StackDirectories.Count > 0

            Dim StrCurrentDirectory As String = StackDirectories.Pop()
            Yield StrCurrentDirectory

            Dim ArrSubDirectories As String() = Directory.GetDirectories(StrCurrentDirectory)
            If BlnPreserveOrder = True Then
                Array.Reverse(ArrSubDirectories)
            End If

            For Each StrSubDirectory As String In ArrSubDirectories
                StackDirectories.Push(StrSubDirectory)
            Next

        Loop

    End Function

    ''' <summary>
    ''' Finds all ZT1 Graphics in a folder and its subfolders. They have no file extension, but so do other files.
    ''' </summary>
    ''' <param name="StrPath">Folder</param>
    ''' <param name="ObjResult">Receives the files which are not ZT1 Graphics as skipped files. May be Nothing.</param>
    Public Function FindGraphics(StrPath As String, Optional ObjResult As ClsBatchResult = Nothing) As Generic.List(Of String)

        Dim LstFiles As New Generic.List(Of String)

        For Each StrFolder As String In EnumerateDirectoriesRecursive(StrPath, True)
            For Each StrFileName As String In Directory.GetFiles(StrFolder)

                If Path.GetExtension(StrFileName) <> vbNullString Then
                    Continue For
                End If

                If MdlFormat.IsGraphicFile(StrFileName) = True Then
                    LstFiles.Add(StrFileName)
                ElseIf IsNothing(ObjResult) = False Then
                    ObjResult.AddSkipped(StrFileName, "This is not a ZT1 Graphic.")
                End If

            Next
        Next

        Return LstFiles

    End Function

    ''' <summary>
    ''' Finds all files with a specific extension in a folder and its subfolders.
    ''' </summary>
    ''' <param name="StrPath">Folder</param>
    ''' <param name="StrExtension">Extension, including the dot</param>
    Public Function FindFiles(StrPath As String, StrExtension As String) As Generic.List(Of String)

        Dim LstFiles As New Generic.List(Of String)

        For Each StrFolder As String In EnumerateDirectoriesRecursive(StrPath)
            LstFiles.AddRange(Directory.GetFiles(StrFolder).Where(Function(f) Path.GetExtension(f).Equals(StrExtension, StringComparison.OrdinalIgnoreCase)))
        Next

        Return LstFiles

    End Function

    ''' <summary>
    ''' Runs an action for each item. If one item fails, the error is logged and the next item is processed.
    ''' </summary>
    ''' <typeparam name="T">Item type, e.g. a file path.</typeparam>
    ''' <param name="ObjResult">Receives the result of each item</param>
    ''' <param name="LstItems">Items to process, e.g. file paths.</param>
    ''' <param name="FnLabel">Turns an item into a short label (e.g. its file name) for the results</param>
    ''' <param name="FnAction">The work per item. Returns the reason if the item is skipped, otherwise Nothing. Errors are raised.</param>
    ''' <param name="BlnParallel">Process more than one item at the same time. Only if the items do not influence each other.</param>
    ''' <param name="ObjProgress">Receives the progress as a percentage. May be Nothing.</param>
    ''' <param name="ObjCancellationToken">Checked between items; on cancellation, stops early.</param>
    Public Sub Run(Of T)(
        ObjResult As ClsBatchResult,
        LstItems As Generic.List(Of T),
        FnLabel As Func(Of T, String),
        FnAction As Func(Of T, String),
        BlnParallel As Boolean,
        ObjProgress As IProgress(Of Integer),
        ObjCancellationToken As CancellationToken
    )

        Dim IntDone As Integer = 0

        Dim ActItem As Action(Of T) =
            Sub(ObjItem As T)

                Try
                    Dim StrSkipReason As String = FnAction(ObjItem)
                    If StrSkipReason = vbNullString Then
                        ObjResult.AddSuccess(FnLabel(ObjItem))
                    Else
                        ObjResult.AddSkipped(FnLabel(ObjItem), StrSkipReason)
                    End If
                Catch ex As Exception
                    MdlZTStudio.LogError("MdlBatch", "Run", ObjResult.Title & ": failed to process " & FnLabel(ObjItem), ex)
                    ObjResult.AddFailure(FnLabel(ObjItem), MdlZTStudio.GetReason(ex))
                End Try

                ' Only report if there is a visible difference
                Dim IntNow As Integer = Interlocked.Increment(IntDone)
                If IsNothing(ObjProgress) = False AndAlso IntNow * 100L \ LstItems.Count <> (IntNow - 1) * 100L \ LstItems.Count Then
                    ObjProgress.Report(CInt(IntNow * 100L \ LstItems.Count))
                End If

            End Sub

        If BlnParallel = True Then

            Parallel.ForEach(LstItems,
                Sub(ObjItem As T, ObjState As ParallelLoopState)
                    If ObjCancellationToken.IsCancellationRequested = True Then
                        ObjState.Stop()
                    Else
                        ActItem(ObjItem)
                    End If
                End Sub)

        Else

            For Each ObjItem As T In LstItems
                If ObjCancellationToken.IsCancellationRequested = True Then
                    Exit For
                End If
                ActItem(ObjItem)
            Next

        End If

        ObjResult.Cancelled = ObjCancellationToken.IsCancellationRequested And IntDone < LstItems.Count

    End Sub

    ''' <summary>
    ''' Runs a complete batch operation on a background thread, so windows keep responding.
    ''' Meanwhile, errors do not show windows.
    ''' </summary>
    ''' <param name="FnBatch">Batch operation</param>
    Public Function RunInBackground(FnBatch As Func(Of ClsBatchResult)) As Task(Of ClsBatchResult)

        Dim BlnOriginalBatch As Boolean = BlnBatchOperationRunning
        Dim BlnOriginalTask As Boolean = BlnTaskRunning
        BlnBatchOperationRunning = True
        BlnTaskRunning = True

        Return Task.Run(
            Function()
                Try
                    Dim ObjResult As ClsBatchResult = FnBatch()
                    MdlZTStudio.Log(ZTStudioLogLevel.Information, "MdlBatch", "RunInBackground", ObjResult.GetSummary())
                    Return ObjResult
                Finally
                    BlnBatchOperationRunning = BlnOriginalBatch
                    BlnTaskRunning = BlnOriginalTask
                End Try
            End Function)

    End Function

    ''' <summary>
    ''' Attempts to create .ani file for each animation. Experimental.
    ''' </summary>
    ''' <param name="LstFolders">Folders with ZT1 Graphics</param>
    ''' <param name="ObjResult">Receives errors</param>
    Sub WriteAniFiles(LstFolders As IEnumerable(Of String), ObjResult As ClsBatchResult)

        If Cfg_Export_ZT1_Ani = 0 Then
            Exit Sub
        End If

        For Each StrFolder As String In LstFolders.Distinct(StringComparer.OrdinalIgnoreCase)

            Dim StrFileName As String = ClsAniFile.GetFileName(StrFolder)

            Try
                Dim ObjAniFile As New ClsAniFile(StrFileName)
                ObjAniFile.CreateAniConfig()
            Catch ex As Exception
                MdlZTStudio.LogError("MdlBatch", "WriteAniFiles", "Failed to create " & StrFileName, ex)
                ObjResult.AddFailure(StrFileName, MdlZTStudio.GetReason(ex))
            End Try

        Next

    End Sub

    ''' <summary>
    ''' Deletes files
    ''' </summary>
    ''' <param name="LstFiles">Files</param>
    ''' <param name="ObjResult">Receives errors</param>
    ''' <returns>Number of deleted files</returns>
    Public Function DeleteFiles(LstFiles As IEnumerable(Of String), ObjResult As ClsBatchResult) As Integer

        Dim IntDeleted As Integer = 0

        For Each StrFileName As String In LstFiles
            Try
                File.Delete(StrFileName)
                IntDeleted += 1
            Catch ex As Exception
                MdlZTStudio.LogError("MdlBatch", "DeleteFiles", "Could not delete " & StrFileName, ex)
                ObjResult.AddFailure(StrFileName, "Could not be deleted: " & MdlZTStudio.GetReason(ex))
            End Try
        Next

        Return IntDeleted

    End Function

End Module

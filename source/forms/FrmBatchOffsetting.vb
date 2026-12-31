

Imports System.Threading

''' <summary>
''' <para>
'''     Form which allows to specify offsets which are applied to all views within the selected folder.
''' </para>
''' <para>
'''     This is specifically meant for importing images from a different program, such as Blender;
'''     where it is possible the animal's (Y) offset needs to be adjusted for each frame in every view.
''' </para>
''' </summary>
Public Class FrmBatchOffsetFix

    ''' <summary>
    ''' Tracks cancellation of the batch offset fix currently running, if any.
    ''' </summary>
    Private ObjCancellationTokenSource As CancellationTokenSource

    ''' <summary>
    ''' Initializes window
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub FrmBatchRotationFix_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        ' Take icon from main screen
        Me.Icon = FrmMain.Icon

        ' Assume default folder
        If TxtFolder.Text = "" Then
            TxtFolder.Text = Cfg_path_Root
        End If

    End Sub

    ''' <summary>
    ''' On click, run batch rotation fixing
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Async Sub BtnBatchOffsetting_Click(sender As Object, e As EventArgs) Handles BtnBatchOffsettFix.Click

        ' The .ani files need paths which are relative to the root folder
        If (TxtFolder.Text.TrimEnd("\"c) & "\").StartsWith(Cfg_Path_Root.TrimEnd("\"c) & "\", StringComparison.OrdinalIgnoreCase) = False OrElse IO.Directory.Exists(TxtFolder.Text) = False Then
            MdlZTStudio.HandledError(Me.GetType().FullName, "BtnBatchOffsetting_Click", "Select a folder in the root folder: " & Cfg_Path_Root)
            Exit Sub
        End If

        ' Prevent double click, clicking too fast etc.
        ' Re-enable this when the batch process has finished.
        BtnBatchOffsettFix.Enabled = False
        btnSelect.Enabled = False
        BtnCancel.Enabled = True

        ObjCancellationTokenSource = New CancellationTokenSource()
        Dim ObjProgress As New Progress(Of Integer)(Sub(i) PBProgress.Value = i)
        Dim ObjResult As ClsBatchResult = Nothing

        Try
            ' Runs procedure
            ObjResult = Await MdlTasks.BatchOffsetFixFolderZT1(TxtFolder.Text, New Point(numLeftRight.Value, numUpDown.Value), ObjProgress, ObjCancellationTokenSource.Token)
        Catch ex As Exception
            MdlZTStudio.UnhandledError(Me.GetType().FullName, "BtnBatchOffsetting_Click", ex, False)
        Finally
            ObjCancellationTokenSource.Dispose()
            ObjCancellationTokenSource = Nothing

            BtnBatchOffsettFix.Enabled = True
            btnSelect.Enabled = True
            BtnCancel.Enabled = False
        End Try

        If IsNothing(ObjResult) = False Then
            FrmReport.ShowResult(Me, ObjResult)
        End If

    End Sub

    ''' <summary>
    ''' On click, requests cancellation of the running batch offset fix.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub BtnCancel_Click(sender As Object, e As EventArgs) Handles BtnCancel.Click

        If IsNothing(ObjCancellationTokenSource) = False Then
            ObjCancellationTokenSource.Cancel()
        End If

        BtnCancel.Enabled = False

    End Sub

    ''' <summary>
    ''' On click, show folder selection dialog
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Sub BtnSelect_Click(sender As Object, e As EventArgs) Handles btnSelect.Click

        ' Allows user to select a different folder
        With dlgBrowseFolder

            .SelectedPath = TxtFolder.Text

            .ShowNewFolderButton = False ' 20190825 this used to be true?! Why would a new folder be created at this point?
            .Description = "Select the folder which contains the ZT1 Graphics."
            .ShowDialog()

            TxtFolder.Text = .SelectedPath

        End With

    End Sub

    ''' <summary>
    ''' Handles form closing. The task runs in the background: cancel it, and wait until everything is restored.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">FormClosingEventArgs</param>
    Private Sub FrmBatchOffsetFix_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing

        If IsNothing(ObjCancellationTokenSource) = False Then
            ObjCancellationTokenSource.Cancel()
            BtnCancel.Enabled = False
            e.Cancel = True
        End If

    End Sub

End Class

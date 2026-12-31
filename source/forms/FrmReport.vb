Imports System.Threading

''' <summary>
''' Runs a task with a progress bar, and shows its result
''' </summary>
Public Class FrmReport
    Inherits Form

    Private ReadOnly TxtResult As New TextBox With {.Dock = DockStyle.Fill, .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Both, .WordWrap = False, .Font = New Font("Consolas", 8.25!), .BackColor = SystemColors.Window}
    Private ReadOnly PBProgress As New ProgressBar With {.Dock = DockStyle.Top, .Height = 20}
    Private ReadOnly BtnCopy As New Button With {.Text = "Copy", .AutoSize = True, .Enabled = False}
    Private ReadOnly BtnClose As New Button With {.Text = "Close", .AutoSize = True}

    Private FnTask As Func(Of IProgress(Of Integer), CancellationToken, Task(Of ClsBatchResult)) = Nothing
    Private ObjCancellationTokenSource As CancellationTokenSource = Nothing

    Private Sub New(StrTitle As String)

        Me.Text = StrTitle
        Me.Font = New Font("Segoe UI", 8.25!)
        Me.ClientSize = New Size(760, 440)
        Me.MinimumSize = New Size(400, 250)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False
        Me.Icon = FrmMain.Icon

        Dim PnlButtons As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .FlowDirection = FlowDirection.RightToLeft, .Height = 40, .Padding = New Padding(5)}
        PnlButtons.Controls.AddRange({BtnClose, BtnCopy})
        AddHandler BtnCopy.Click, Sub(sender As Object, e As EventArgs) Clipboard.SetText(TxtResult.Text)
        AddHandler BtnClose.Click, Sub(sender As Object, e As EventArgs) Me.Close()

        Me.Controls.Add(TxtResult)
        Me.Controls.Add(PBProgress)
        Me.Controls.Add(PnlButtons)
        Me.CancelButton = BtnClose

    End Sub

    ''' <summary>
    ''' Runs a task and shows its result
    ''' </summary>
    ''' <param name="ObjOwner">Parent window</param>
    ''' <param name="StrTitle">Title</param>
    ''' <param name="FnTask">Starts the task</param>
    Public Shared Sub RunTask(ObjOwner As Form, StrTitle As String, FnTask As Func(Of IProgress(Of Integer), CancellationToken, Task(Of ClsBatchResult)))

        Using ObjForm As New FrmReport(StrTitle)
            ObjForm.FnTask = FnTask
            ObjForm.ShowDialog(ObjOwner)
        End Using

    End Sub

    ''' <summary>
    ''' Shows a result
    ''' </summary>
    ''' <param name="ObjOwner">Parent window</param>
    ''' <param name="ObjResult">Result</param>
    Public Shared Sub ShowResult(ObjOwner As Form, ObjResult As ClsBatchResult)

        Using ObjForm As New FrmReport(ObjResult.Title)
            ObjForm.PBProgress.Visible = False
            ObjForm.SetResult(ObjResult.GetSummary())
            ObjForm.ShowDialog(ObjOwner)
        End Using

    End Sub

    Private Sub SetResult(StrResult As String)
        TxtResult.Text = StrResult
        TxtResult.Select(0, 0)
        BtnCopy.Enabled = True
    End Sub

    ''' <summary>
    ''' Starts the task once the window is visible
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">EventArgs</param>
    Private Async Sub FrmReport_Shown(sender As Object, e As EventArgs) Handles Me.Shown

        If IsNothing(FnTask) = True Then
            Exit Sub
        End If

        ObjCancellationTokenSource = New CancellationTokenSource()
        BtnClose.Text = "Cancel"
        TxtResult.Text = "Busy..."

        Try
            Dim ObjResult As ClsBatchResult = Await FnTask(New Progress(Of Integer)(Sub(i) PBProgress.Value = i), ObjCancellationTokenSource.Token)
            Me.SetResult(ObjResult.GetSummary())
        Catch ex As Exception
            MdlZTStudio.LogError(Me.GetType().FullName, "FrmReport_Shown", Me.Text, ex)
            Me.SetResult(MdlZTStudio.GetReason(ex))
        Finally
            ObjCancellationTokenSource.Dispose()
            ObjCancellationTokenSource = Nothing
            BtnClose.Text = "Close"
            BtnClose.Enabled = True
        End Try

    End Sub

    ''' <summary>
    ''' While the task is running, closing the window only cancels it. The result shows what was done.
    ''' </summary>
    ''' <param name="sender">Object</param>
    ''' <param name="e">FormClosingEventArgs</param>
    Private Sub FrmReport_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing

        If IsNothing(ObjCancellationTokenSource) = False Then
            ObjCancellationTokenSource.Cancel()
            BtnClose.Enabled = False
            e.Cancel = True
        End If

    End Sub

End Class

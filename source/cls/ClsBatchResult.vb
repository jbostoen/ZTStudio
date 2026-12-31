Imports System.Text

''' <summary>
''' Result of an action on one or more files: what succeeded, what failed and why.
''' </summary>
Public Class ClsBatchResult

    Private ReadOnly ObjLock As New Object()

    Public Title As String
    Public Succeeded As New Generic.List(Of String)
    Public Failed As New Generic.List(Of KeyValuePair(Of String, String)) ' File, reason
    Public Skipped As New Generic.List(Of KeyValuePair(Of String, String)) ' File, reason
    Public Messages As New Generic.List(Of String) ' Other details
    Public Cancelled As Boolean = False

    Public Sub New(StrTitle As String)
        Me.Title = StrTitle
    End Sub

    ' More than one thread can add results at the same time

    Public Sub AddSuccess(StrItem As String)
        SyncLock ObjLock
            Me.Succeeded.Add(StrItem)
        End SyncLock
    End Sub

    Public Sub AddFailure(StrItem As String, StrReason As String)
        SyncLock ObjLock
            Me.Failed.Add(New KeyValuePair(Of String, String)(StrItem, StrReason))
        End SyncLock
    End Sub

    Public Sub AddSkipped(StrItem As String, StrReason As String)
        SyncLock ObjLock
            Me.Skipped.Add(New KeyValuePair(Of String, String)(StrItem, StrReason))
        End SyncLock
    End Sub

    Public Sub AddMessage(StrMessage As String)
        SyncLock ObjLock
            Me.Messages.Add(StrMessage)
        End SyncLock
    End Sub

    ''' <summary>
    ''' Whether everything went well
    ''' </summary>
    Public ReadOnly Property IsSuccess As Boolean
        Get
            Return Me.Failed.Count = 0 And Me.Cancelled = False
        End Get
    End Property

    ''' <summary>
    ''' Text for users
    ''' </summary>
    Public Function GetSummary() As String

        Dim SbText As New StringBuilder()

        SbText.AppendLine(Me.Title & ": " & If(Me.Cancelled, "cancelled.", If(Me.Failed.Count = 0, "finished.", "finished, but some files failed.")))
        SbText.AppendLine(Me.Succeeded.Count & " succeeded, " & Me.Failed.Count & " failed, " & Me.Skipped.Count & " skipped.")

        AddItems(SbText, "Failed", Me.Failed)
        AddItems(SbText, "Skipped", Me.Skipped)

        If Me.Messages.Count > 0 Then
            SbText.AppendLine()
            For Each StrMessage As String In Me.Messages
                SbText.AppendLine(StrMessage)
            Next
        End If

        Return SbText.ToString()

    End Function

    Private Shared Sub AddItems(SbText As StringBuilder, StrTitle As String, LstItems As Generic.List(Of KeyValuePair(Of String, String)))

        If LstItems.Count = 0 Then
            Exit Sub
        End If

        SbText.AppendLine()
        SbText.AppendLine(StrTitle & ":")

        For Each ObjItem As KeyValuePair(Of String, String) In LstItems.OrderBy(Function(i) i.Key, StringComparer.OrdinalIgnoreCase)
            SbText.AppendLine("- " & ObjItem.Key & ": " & ObjItem.Value)
        Next

    End Sub

End Class

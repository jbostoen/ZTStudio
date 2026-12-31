''' <summary>
''' Shows an unexpected error with all details. The user can continue or close ZT Studio.
''' </summary>
Public Class FrmError
    Inherits Form

    ''' <summary>
    ''' New window
    ''' </summary>
    ''' <param name="StrMessage">Short message</param>
    ''' <param name="StrDetails">All details for a bug report</param>
    Public Sub New(StrMessage As String, StrDetails As String)

        Me.Text = "Unexpected error occurred"
        Me.Font = New Font("Segoe UI", 8.25!)
        Me.ClientSize = New Size(640, 400)
        Me.MinimumSize = New Size(480, 300)
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.ShowIcon = False
        Me.MinimizeBox = False

        Dim TxtDetails As New TextBox With {.Dock = DockStyle.Fill, .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Both, .WordWrap = False, .Text = StrDetails, .Font = New Font("Consolas", 8.25!)}

        Dim LblMessage As New Label With {
            .Dock = DockStyle.Top,
            .Height = 90,
            .Padding = New Padding(9),
            .Text = "Sorry, but an unexpected error occurred:" & vbCrLf & StrMessage & vbCrLf & vbCrLf &
                "If you can repeat this error, feel free to report it at " & Cfg_GitHub_URL & "." & vbCrLf &
                "Add the steps to reproduce it, the details below and the relevant files."
        }

        Dim PnlButtons As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .FlowDirection = FlowDirection.RightToLeft, .Height = 40, .Padding = New Padding(5)}
        Dim BtnClose As New Button With {.Text = "Close ZT Studio", .AutoSize = True, .DialogResult = DialogResult.Abort}
        Dim BtnContinue As New Button With {.Text = "Continue", .AutoSize = True, .DialogResult = DialogResult.OK}
        Dim BtnCopy As New Button With {.Text = "Copy details", .AutoSize = True}
        AddHandler BtnCopy.Click, Sub(sender As Object, e As EventArgs) Clipboard.SetText(StrDetails)
        PnlButtons.Controls.AddRange({BtnClose, BtnContinue, BtnCopy})

        Me.Controls.Add(TxtDetails)
        Me.Controls.Add(LblMessage)
        Me.Controls.Add(PnlButtons)
        Me.AcceptButton = BtnContinue
        Me.CancelButton = BtnContinue
        Me.ActiveControl = BtnContinue

    End Sub

End Class

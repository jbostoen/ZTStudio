Imports System.IO
Imports System.Reflection
Imports System.Runtime.InteropServices

''' <summary>
''' Which kind of ZTStudioException subclass should be raised by HandledError/UnhandledError.
''' Defaults to General everywhere existing call sites don't specify one, so adding this did not
''' require touching every existing call site.
''' </summary>
Public Enum ZTStudioErrorCategory
    General
    FileFormat  ' Parsing/writing a ZT1 Graphic, .pal, .ani, or .gpl/.PNG palette import.
    Config      ' Loading/writing ZT Studio's own settings.cfg.
End Enum

''' <summary>
''' How much is written to the log file. Each level includes the previous ones.
''' </summary>
Public Enum ZTStudioLogLevel
    None = 0
    Errors = 1
    Information = 2
    Trace = 3
End Enum

''' <summary>
''' Handles various tasks related to the program: errors, messages, logging
''' </summary>
Module MdlZTStudio

    <DllImport("kernel32", SetLastError:=True)>
    Private Function AttachConsole(IntProcessId As Integer) As Boolean
    End Function

    ''' <summary>
    ''' Maximum size of the log file (in bytes). Once it's larger, a new one is started. One older log file is kept.
    ''' </summary>
    Private Const IntMaxLogFileSize As Integer = 5 * 1024 * 1024

    Private StrLogFilePath_Cache As String = vbNullString

    ''' <summary>
    ''' Guards writes to the log file. Batch operations run on background threads, so more than one entry may be
    ''' written at the same time.
    ''' </summary>
    Private ReadOnly ObjLogFileLock As New Object()

    ''' <summary>
    ''' Whether windows can not be shown: ZT Studio runs an action from the command line, or a batch operation is running in the background.
    ''' </summary>
    Public ReadOnly Property IsSilent As Boolean
        Get
            Return BlnUnattended Or BlnBatchOperationRunning
        End Get
    End Property

    ''' <summary>
    ''' Constructs the right ZTStudioException subclass for the given category, so callers of
    ''' HandledError/UnhandledError can Catch a specific failure kind (e.g. ZTStudioFileFormatException)
    ''' instead of having to string-match the generic base type's message.
    ''' </summary>
    Private Function CreateException(StrClass As String, StrMethod As String, ObjException As Exception, ObjCategory As ZTStudioErrorCategory) As ZTStudioException

        Dim ObjResult As ZTStudioException

        Select Case ObjCategory
            Case ZTStudioErrorCategory.FileFormat
                ObjResult = New ZTStudioFileFormatException(StrClass, StrMethod, ObjException)
            Case ZTStudioErrorCategory.Config
                ObjResult = New ZTStudioConfigException(StrClass, StrMethod, ObjException)
            Case Else
                ObjResult = New ZTStudioException(StrClass, StrMethod, ObjException)
        End Select

        ' Already logged, and shown if possible
        ObjResult.Reported = True
        Return ObjResult

    End Function

    ''' <summary>
    ''' Whether an error was already logged and shown
    ''' </summary>
    Private Function IsReported(ObjException As Exception) As Boolean

        Do While IsNothing(ObjException) = False
            If TypeOf ObjException Is ZTStudioException AndAlso DirectCast(ObjException, ZTStudioException).Reported = True Then
                Return True
            End If
            ObjException = ObjException.InnerException
        Loop

        Return False

    End Function

    ''' <summary>
    ''' Whether an error is caused by a file or by input, rather than by a bug in ZT Studio.
    ''' </summary>
    Public Function IsExpected(ObjException As Exception) As Boolean

        ObjException = GetCause(ObjException)
        Return TypeOf ObjException Is IOException OrElse
            TypeOf ObjException Is InvalidDataException OrElse
            TypeOf ObjException Is UnauthorizedAccessException OrElse
            TypeOf ObjException Is InvalidOperationException

    End Function

    ''' <summary>
    ''' Removes exceptions which only wrap another one, without adding information for users.
    ''' </summary>
    Private Function GetCause(ObjException As Exception) As Exception

        Do While IsNothing(ObjException.InnerException) = False AndAlso
            (TypeOf ObjException Is ZTStudioException OrElse TypeOf ObjException Is AggregateException OrElse TypeOf ObjException Is TargetInvocationException)
            ObjException = ObjException.InnerException
        Loop

        Return ObjException

    End Function

    ''' <summary>
    ''' The message of an error, as it should be shown to users.
    ''' </summary>
    Public Function GetReason(ObjException As Exception) As String
        Return GetCause(ObjException).Message
    End Function

    ''' <summary>
    ''' To make unexpected errors look more generic, most of them are now handled by this method.
    ''' The user can choose to continue or to close ZT Studio.
    ''' </summary>
    ''' <param name="StrClass">Class </param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="ObjException">Exception that occurred</param>
    ''' <param name="BlnRaiseException">Raise the exception again, so the calling method stops too. The error is not shown a second time.</param>
    ''' <param name="ObjCategory">Which ZTStudioException subclass to raise. Defaults to General.</param>
    Sub UnhandledError(StrClass As String, StrMethod As String, ObjException As Exception, BlnRaiseException As Boolean, Optional ObjCategory As ZTStudioErrorCategory = ZTStudioErrorCategory.General)

        If IsReported(ObjException) = False Then

            MdlZTStudio.LogError(StrClass, StrMethod, "Unexpected error", ObjException)

            If IsSilent = False Then
                ShowError(StrClass, StrMethod, ObjException)
            End If

        End If

        ' There is nobody who can see a window. The code which started the action or batch will report this error.
        If BlnRaiseException = True Or IsSilent = True Then
            Throw CreateException(StrClass, StrMethod, ObjException, ObjCategory)
        End If

    End Sub

    ''' <summary>
    ''' Shows an error. Problems with a file only need a message, a bug also needs details.
    ''' </summary>
    Private Sub ShowError(StrClass As String, StrMethod As String, ObjException As Exception)

        If IsExpected(ObjException) = True Then
            MsgBox(GetReason(ObjException), MsgBoxStyle.ApplicationModal + MsgBoxStyle.OkOnly + MsgBoxStyle.Critical, "Error occurred")
            Exit Sub
        End If

        Using ObjForm As New FrmError(GetReason(ObjException), GetErrorDetails(StrClass, StrMethod, ObjException))
            If ObjForm.ShowDialog() = DialogResult.Abort Then
                Environment.Exit(3)
            End If
        End Using

    End Sub

    ''' <summary>
    ''' All details which are useful in a bug report
    ''' </summary>
    Private Function GetErrorDetails(StrClass As String, StrMethod As String, ObjException As Exception) As String
        Return Application.ProductName & " " & Application.ProductVersion & vbCrLf &
            Environment.OSVersion.VersionString & ", .NET " & Environment.Version.ToString() & vbCrLf &
            StrClass & "::" & StrMethod & "()" & vbCrLf & vbCrLf &
            ObjException.ToString()
    End Function

    ''' <summary>
    ''' Last-resort safety net for errors which were not handled anywhere else.
    ''' </summary>
    ''' <param name="ObjException">Exception</param>
    Public Sub ReportException(ObjException As Exception)

        Try

            ' Already shown. The exception was only used to stop the current action.
            If IsReported(ObjException) = True Then
                Exit Sub
            End If

            MdlZTStudio.LogError("MdlZTStudio", "ReportException", "This error was not handled anywhere else", ObjException)

            If BlnUnattended = True Then
                Environment.Exit(3)
            End If

            ShowError("MdlZTStudio", "ReportException", ObjException)

        Catch ex As Exception
            ' As a last-resort handler, this must not itself throw
            Environment.Exit(3)
        End Try

    End Sub

    ''' <summary>
    ''' To make expected errors look more generic, most of them are now handled by this method. Some parameters are only meant for tracing details.
    ''' </summary>
    ''' <param name="StrClass">Class </param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="StrMessage">Message</param>
    ''' <param name="BlnFatal">Fatal error. Defaults to false.</param>
    ''' <param name="ObjException">Exception that occurred, if any. Defaults to Nothing.</param>
    ''' <param name="ObjCategory">Which ZTStudioException subclass to raise. Defaults to General.</param>
    Sub HandledError(StrClass As String, StrMethod As String, StrMessage As String, Optional BlnFatal As Boolean = False, Optional ObjException As Exception = Nothing, Optional ObjCategory As ZTStudioErrorCategory = ZTStudioErrorCategory.General)

        If IsNothing(ObjException) = False Then

            If IsReported(ObjException) = True Then
                Exit Sub
            End If

            ' Mention the cause, unless it's already part of the message
            Dim StrReason As String = GetReason(ObjException)
            If StrMessage.Contains(StrReason) = False Then
                StrMessage = StrMessage & vbCrLf & vbCrLf & StrReason
            End If

        End If

        MdlZTStudio.LogError(StrClass, StrMethod, StrMessage, ObjException)

        If IsSilent = True Then
            ' There is nobody who can see a window. Raise instead, so the code which started the action or batch can
            ' report the failure and continue with the next file.
            Throw CreateException(StrClass, StrMethod, New InvalidOperationException(StrMessage, ObjException), ObjCategory)
        End If

        If BlnFatal = True Then
            StrMessage = StrMessage & vbCrLf & vbCrLf & "Since this error may lead to other issues, " & Application.ProductName & " will now close completely."
        End If

        MsgBox(StrMessage, MsgBoxStyle.ApplicationModal + MsgBoxStyle.OkOnly + MsgBoxStyle.Critical, "Error occurred")

        If BlnFatal = True Then
            Environment.Exit(3)
        End If

    End Sub


    ''' <summary>
    ''' Full path to the log file, alongside the executable. If it's not possible to write there (Program Files), it's in the user's local application data.
    ''' </summary>
    ReadOnly Property StrLogFilePath As String
        Get

            If StrLogFilePath_Cache = vbNullString Then

                Dim StrFileName As String = Path.Combine(Application.StartupPath, "ZTStudio.log")
                Try
                    Using File.Open(StrFileName, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)
                    End Using
                Catch ex As Exception
                    Dim StrFolder As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZT Studio")
                    Directory.CreateDirectory(StrFolder)
                    StrFileName = Path.Combine(StrFolder, "ZTStudio.log")
                End Try
                StrLogFilePath_Cache = StrFileName

            End If

            Return StrLogFilePath_Cache

        End Get
    End Property

    ''' <summary>
    ''' Use a different log file
    ''' </summary>
    ''' <param name="StrFileName">File name</param>
    Public Sub SetLogFile(StrFileName As String)
        StrLogFilePath_Cache = Path.GetFullPath(StrFileName)
    End Sub

    ''' <summary>
    ''' Writes an entry to the log file, if the log level in the settings includes it. Failures while logging are ignored;
    ''' logging must never be a source of crashes itself.
    ''' </summary>
    ''' <param name="ObjLevel">Level of this entry</param>
    ''' <param name="StrClass">Class</param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="StrMessage">Message</param>
    Public Sub Log(ObjLevel As ZTStudioLogLevel, StrClass As String, StrMethod As String, StrMessage As String)

        If ObjLevel > Cfg_LogLevel Then
            Exit Sub
        End If

        Dim StrEntry As String = Now.ToString("yyyy-MM-dd HH:mm:ss.fff") & " [" & ObjLevel.ToString() & "] " & StrClass & "::" & StrMethod & "(): " & StrMessage & vbCrLf

        Try

            SyncLock ObjLogFileLock

                Dim ObjFile As New FileInfo(MdlZTStudio.StrLogFilePath)
                If ObjFile.Exists = True AndAlso ObjFile.Length > IntMaxLogFileSize Then
                    File.Delete(ObjFile.FullName & ".old")
                    File.Move(ObjFile.FullName, ObjFile.FullName & ".old")
                End If

                File.AppendAllText(MdlZTStudio.StrLogFilePath, StrEntry)

            End SyncLock

        Catch ex As Exception
            Debug.Print("Could not write to the log file: " & ex.Message)
        End Try

    End Sub

    ''' <summary>
    ''' Writes an error to the log file
    ''' </summary>
    ''' <param name="StrClass">Class</param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="StrMessage">Contextual message, e.g. which file was being processed</param>
    ''' <param name="ObjException">Exception that occurred, if any. Defaults to Nothing.</param>
    Sub LogError(StrClass As String, StrMethod As String, StrMessage As String, Optional ObjException As Exception = Nothing)

        If IsNothing(ObjException) = False Then
            StrMessage = StrMessage & vbCrLf & ObjException.ToString()
        End If
        Log(ZTStudioLogLevel.Errors, StrClass, StrMethod, StrMessage)

    End Sub

    ''' <summary>
    ''' To make tracing look more generic
    ''' </summary>
    ''' <param name="StrClass">Class</param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="StrMessage">Message</param>
    Sub Trace(StrClass As String, StrMethod As String, StrMessage As String)
        Log(ZTStudioLogLevel.Trace, StrClass, StrMethod, StrMessage)
    End Sub

    ''' <summary>
    ''' To make information message boxes more generic, most of them are now handled by this method. Some parameters are only meant for tracing details.
    ''' </summary>
    ''' <param name="StrClass">Class </param>
    ''' <param name="StrMethod">Method</param>
    ''' <param name="StrMessage">Message</param>
    Sub InfoBox(StrClass As String, StrMethod As String, StrMessage As String)

        Log(ZTStudioLogLevel.Information, StrClass, StrMethod, StrMessage)

        If IsSilent = False Then
            MsgBox(StrMessage, MsgBoxStyle.Information + MsgBoxStyle.ApplicationModal + MsgBoxStyle.OkOnly, "ZT Studio")
        End If

    End Sub

    ''' <summary>
    ''' Asks a question. The default answer is no.
    ''' </summary>
    ''' <param name="StrMessage">Question</param>
    ''' <param name="StrTitle">Title</param>
    ''' <returns>Boolean. Always False if there is nobody who can answer.</returns>
    Public Function Confirm(StrMessage As String, StrTitle As String) As Boolean

        If IsSilent = True Then
            Return False
        End If

        Return MsgBox(StrMessage, MsgBoxStyle.YesNo + MsgBoxStyle.Question + MsgBoxStyle.DefaultButton2 + MsgBoxStyle.ApplicationModal, StrTitle) = MsgBoxResult.Yes

    End Function

    ''' <summary>
    ''' Windows programs have no console. This connects to the one in which ZT Studio was started, if any.
    ''' </summary>
    Public Sub UseConsole()

        Const IntParentProcess As Integer = -1

        If Console.IsOutputRedirected = False Then
            AttachConsole(IntParentProcess)
        End If

    End Sub

End Module

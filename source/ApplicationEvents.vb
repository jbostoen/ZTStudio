Namespace My

    ' The following events are available for MyApplication:
    ' 
    ' Startup: Raised when the application starts, before the startup form is created.
    ' Shutdown: Raised after all application forms are closed.  This event is not raised if the application terminates abnormally.
    ' UnhandledException: Raised if the application encounters an unhandled exception.
    ' StartupNextInstance: Raised when launching a single-instance application and the application is already active. 
    ' NetworkAvailabilityChanged: Raised when the network connection is connected or disconnected.
    Partial Friend Class MyApplication

        Private Sub MyApplication_Startup(sender As Object, e As ApplicationServices.StartupEventArgs) Handles Me.Startup

            MdlCommandLine.StartUp()


        End Sub

        ''' <summary>
        ''' Last-resort safety net for exceptions that were not caught anywhere else in the application.
        ''' </summary>
        Private Sub MyApplication_UnhandledException(sender As Object, e As ApplicationServices.UnhandledExceptionEventArgs) Handles Me.UnhandledException

            ' Closes ZT Studio if the user prefers this
            MdlZTStudio.ReportException(e.Exception)
            e.ExitApplication = False

        End Sub
    End Class



End Namespace


Imports System.IO
Imports System.Threading.Tasks

''' <summary>
''' Processes the arguments with which ZT Studio is started
''' </summary>
Module MdlCommandLine

    ' Exit codes for scripts
    Private Const IntExitSuccess As Integer = 0
    Private Const IntExitFailed As Integer = 1 ' At least one file failed
    Private Const IntExitInvalidArguments As Integer = 2
    Private Const IntExitUnexpectedError As Integer = 3

    ' Not remembered. Only meaningful for certain actions.
    Private IntExtraOffsetX As Integer = 0
    Private IntExtraOffsetY As Integer = 0
    Private StrExtraDestination As String = ""
    Private StrExtraCompareWith As String = ""

    ''' <summary>
    ''' Loads the settings, processes the command line arguments and runs the action, if there is one.
    ''' </summary>
    Public Sub StartUp()

        ' All errors which are not handled elsewhere
        AddHandler Application.ThreadException, Sub(sender As Object, e As Threading.ThreadExceptionEventArgs) MdlZTStudio.ReportException(e.Exception)

        Dim StrAction As String = ""
        Dim StrActionValue As String = ""

        Try

            ' Find out first whether windows can be shown
            BlnUnattended = Environment.GetCommandLineArgs().Skip(1).Any(Function(a) a.StartsWith("/action.", StringComparison.OrdinalIgnoreCase))

            ' Load the initial config.
            ' settings.cfg contains the default values.
            ' Some parameters can be overwritten by the command line parameters; but they are not stored permanently.
            MdlConfig.Load()

            ' See which action was specified, but only run it after processing all arguments.
            ' Users could assume the order of parameters doesn't matter, for instance:
            ' ZTStudio.exe /action.convertfolder.topng:<path> /exportOptions.pngCrop:1
            For Each StrArgument As String In Environment.GetCommandLineArgs().Skip(1)

                ' Arguments are specified as:  ZTStudio.exe /arg1:<val1> /argN=<valN>
                Dim IntSeparator As Integer = StrArgument.IndexOfAny({":"c, "="c})
                Dim StrName As String = If(IntSeparator < 0, StrArgument, StrArgument.Substring(0, IntSeparator)).ToLower()
                ' A path which ends with \ before a quote (/paths.root:"C:\zoo\") contains that quote
                Dim StrValue As String = If(IntSeparator < 0, "", StrArgument.Substring(IntSeparator + 1).Trim(""""c))

                If StrName.StartsWith("/action.") = True Then

                    If StrAction <> "" Then
                        Throw New ArgumentException("Only one action can be specified.")
                    End If
                    StrAction = StrName.Substring(8)
                    StrActionValue = StrValue

                Else
                    ApplySetting(StrName, StrValue)
                End If

            Next

            ' These actions do not need the root folder
            If StrAction <> "selftest" AndAlso (StrAction <> "extractztd" OrElse StrExtraDestination = "") Then
                MdlConfig.CheckPaths()
            End If

        Catch ex As ArgumentException When BlnUnattended = True

            Finish(ex.Message, IntExitInvalidArguments)

        Catch ex As ArgumentException

            MdlZTStudio.InfoBox("MdlCommandLine", "StartUp", ex.Message)
            MdlConfig.CheckPaths()

        Catch ex As Exception When BlnUnattended = True

            Finish(MdlZTStudio.GetReason(ex), IntExitUnexpectedError)

        End Try

        If BlnUnattended = True Then
            RunAction(StrAction, StrActionValue)
        End If

    End Sub

    ''' <summary>
    ''' Shows the result and closes ZT Studio
    ''' </summary>
    ''' <param name="StrMessage">Result</param>
    ''' <param name="IntExitCode">Exit code</param>
    Private Sub Finish(StrMessage As String, IntExitCode As Integer)

        MdlZTStudio.Log(If(IntExitCode = IntExitSuccess, ZTStudioLogLevel.Information, ZTStudioLogLevel.Errors), "MdlCommandLine", "Finish", "Exit code " & IntExitCode & ". " & StrMessage)

        Try
            MdlZTStudio.UseConsole()
            If IntExitCode >= IntExitInvalidArguments Then
                Console.Error.WriteLine(StrMessage)
            Else
                Console.Out.WriteLine(StrMessage)
            End If
        Catch ex As IOException
            ' There is no console. The result is in the log.
        End Try

        Environment.Exit(IntExitCode)

    End Sub

    ''' <summary>
    ''' Runs an action. ZT Studio closes when it's finished.
    ''' </summary>
    ''' <param name="StrAction">Name of the action</param>
    ''' <param name="StrValue">Value, usually a path. Defaults to the root folder.</param>
    Private Sub RunAction(StrAction As String, StrValue As String)

        Dim StrMessage As String = ""
        Dim IntExitCode As Integer = IntExitSuccess

        Try

            Dim StrPath As String = Path.GetFullPath(If(StrValue = "", Cfg_Path_Root, StrValue))
            Dim ObjTask As Task(Of ClsBatchResult) = Nothing

            ' There is no UI to keep responsive on this command-line path, so simply block until the action finishes.
            Select Case StrAction

                Case "convertfile.topng"
                    CheckPath(StrPath, True, False)
                    MdlTasks.ConvertFileZT1ToPNG(StrPath)
                    StrMessage = "Converted " & StrPath

                Case "convertfile.tozt1"
                    MdlTasks.ConvertFilePNGToZT1(StrPath)
                    StrMessage = "Converted " & StrPath

                Case "convertfolder.topng"
                    CheckPath(StrPath, False, True)
                    ObjTask = MdlTasks.ConvertFolderZT1ToPNG(StrPath)

                Case "convertfolder.tozt1"
                    CheckPath(StrPath, False, True)
                    ObjTask = MdlTasks.ConvertFolderPNGToZT1(StrPath)

                Case "offsetfix"
                    CheckPath(StrPath, False, True)
                    If IntExtraOffsetX = 0 And IntExtraOffsetY = 0 Then
                        Throw New ArgumentException("Specify /extra.offsetX and/or /extra.offsetY.")
                    End If
                    ObjTask = MdlTasks.BatchOffsetFixFolderZT1(StrPath, New Point(IntExtraOffsetX, IntExtraOffsetY))

                Case "validate"
                    CheckPath(StrPath, True, True)
                    ObjTask = MdlValidate.Validate(StrPath)

                Case "optimize"
                    CheckPath(StrPath, True, True)
                    ObjTask = MdlTasks.OptimizeGraphics(StrPath)

                Case "shadowformat"
                    CheckPath(StrPath, True, True)
                    ObjTask = MdlTasks.ConvertToShadowFormat(StrPath)

                Case "compare"
                    CheckPath(StrPath, True, False)
                    CheckPath(StrExtraCompareWith, True, False)
                    Dim ObjFirst As New ClsGraphic(Nothing)
                    Dim ObjSecond As New ClsGraphic(Nothing)
                    ObjFirst.Read(StrPath)
                    ObjSecond.Read(Path.GetFullPath(StrExtraCompareWith))
                    Dim ObjComparison As ClsComparison = MdlCompare.Compare(ObjFirst, ObjSecond)
                    StrMessage = ObjComparison.GetSummary()
                    IntExitCode = If(ObjComparison.IsEqual, IntExitSuccess, IntExitFailed)

                Case "buildztd"
                    If StrValue = "" Then
                        Throw New ArgumentException("Specify the .ztd file: /action.buildztd:<file>")
                    End If
                    ObjTask = MdlZtd.Create(Cfg_Path_Root, StrPath)

                Case "extractztd"
                    CheckPath(StrPath, True, False)
                    ObjTask = MdlZtd.Extract(StrPath, Path.GetFullPath(If(StrExtraDestination = "", Cfg_Path_Root, StrExtraDestination)))

                Case "listhashes"
                    CheckPath(StrPath, False, True)
                    ObjTask = MdlTests.GetHashesOfFilesInFolder(StrPath, StrPath & "\hashes.cfg")

                Case "selftest"
                    ObjTask = MdlTests.RunSelfTest()

                Case "saveconfig"
                    If StrValue <> "0" Then
                        MdlConfig.Write()
                        StrMessage = "Saved the settings."
                    End If

                Case Else
                    Throw New ArgumentException("Unknown action: " & StrAction)

            End Select

            If IsNothing(ObjTask) = False Then
                ObjTask.Wait()
                StrMessage = ObjTask.Result.GetSummary()
                IntExitCode = If(ObjTask.Result.IsSuccess, IntExitSuccess, IntExitFailed)
            End If

        Catch ex As ArgumentException

            StrMessage = ex.Message
            IntExitCode = IntExitInvalidArguments

        Catch ex As Exception

            MdlZTStudio.LogError("MdlCommandLine", "RunAction", "Action " & StrAction & " failed", ex)
            StrMessage = MdlZTStudio.GetReason(ex)
            IntExitCode = If(MdlZTStudio.IsExpected(ex), IntExitFailed, IntExitUnexpectedError)

        End Try

        Finish(StrMessage, IntExitCode)

    End Sub

    ''' <summary>
    ''' Checks whether a file or folder exists
    ''' </summary>
    Private Sub CheckPath(StrPath As String, BlnFile As Boolean, BlnFolder As Boolean)

        If (BlnFile = False OrElse File.Exists(StrPath) = False) AndAlso (BlnFolder = False OrElse Directory.Exists(StrPath) = False) Then
            Throw New ArgumentException("This " & If(BlnFile, If(BlnFolder, "file or folder", "file"), "folder") & " does not exist: " & StrPath)
        End If

    End Sub

    ''' <summary>
    ''' Applies a setting from the command line. It takes priority over the value defined in settings.cfg.
    ''' </summary>
    ''' <param name="StrName">Name in lower case, including the /</param>
    ''' <param name="StrValue">Value</param>
    Private Sub ApplySetting(StrName As String, StrValue As String)

        Select Case StrName

            ' Preview
            Case "/preview.bgcolor" : Cfg_Grid_BackGroundColor = Color.FromArgb(GetNumber(StrName, StrValue, Integer.MinValue, Integer.MaxValue))
            Case "/preview.fgcolor" : Cfg_Grid_ForeGroundColor = Color.FromArgb(GetNumber(StrName, StrValue, Integer.MinValue, Integer.MaxValue))
            Case "/preview.numpixels" : Cfg_Grid_NumPixels = GetNumber(StrName, StrValue, 64, 2048)
            Case "/preview.zoom" : Cfg_Grid_Zoom = GetNumber(StrName, StrValue, 25, 800)
            Case "/preview.footprintx" : Cfg_Grid_FootPrintX = CByte(GetNumber(StrName, StrValue, 1, 50))
            Case "/preview.footprinty" : Cfg_Grid_FootPrintY = CByte(GetNumber(StrName, StrValue, 1, 50))

            ' Paths. Recent paths are ignored.
            Case "/paths.root" : Cfg_Path_Root = StrValue
            Case "/paths.pal8" : Cfg_Path_ColorPals8 = StrValue
            Case "/paths.pal16" : Cfg_Path_ColorPals16 = StrValue

            ' Export options
            Case "/exportoptions.pngcrop" : Cfg_Export_PNG_CanvasSize = GetNumber(StrName, StrValue, 0, 3)
            Case "/exportoptions.pngrenderextraframe" : Cfg_Export_PNG_RenderBGFrame = GetBoolean(StrName, StrValue)
            Case "/exportoptions.pngrenderextragraphic" : Cfg_Export_PNG_RenderBGZT1 = GetBoolean(StrName, StrValue) ' this would require to supply the BG graphic. To implement.
            Case "/exportoptions.pngrendertransparentbg" : Cfg_Export_PNG_TransparentBG = GetBoolean(StrName, StrValue)
            Case "/exportoptions.pngindexed" : Cfg_Export_PNG_Indexed = GetBoolean(StrName, StrValue)
            Case "/exportoptions.pngwriteinfo" : Cfg_Export_PNG_WriteInfo = GetBoolean(StrName, StrValue)
            Case "/exportoptions.zt1alwaysaddztafbytes" : Cfg_Export_ZT1_AlwaysAddZTAFBytes = GetBoolean(StrName, StrValue)
            Case "/exportoptions.zt1ani" : Cfg_Export_ZT1_Ani = GetBoolean(StrName, StrValue)

            ' Conversion options
            Case "/conversionoptions.deleteoriginal" : Cfg_Convert_DeleteOriginal = GetBoolean(StrName, StrValue)
            Case "/conversionoptions.filenamedelimiter" : Cfg_Convert_FileNameDelimiter = StrValue
            Case "/conversionoptions.overwrite" : Cfg_Convert_Overwrite = GetBoolean(StrName, StrValue)
            Case "/conversionoptions.pngfilesindex" : Cfg_Convert_StartIndex = GetNumber(StrName, StrValue, 0, 1)
            Case "/conversionoptions.sharedpalette" : Cfg_Convert_SharedPalette = GetBoolean(StrName, StrValue)

            ' Editing options
            Case "/editing.animationspeed" : Cfg_Frame_DefaultAnimSpeed = GetNumber(StrName, StrValue, 1, 1000)
            Case "/editing.individualrotationfix" : Cfg_Editor_RotFix_IndividualFrame = GetBoolean(StrName, StrValue)
            Case "/editing.keepsharedpalette" : Cfg_Editor_KeepSharedPalette = GetBoolean(StrName, StrValue)
            Case "/editing.autoreload" : Cfg_Editor_AutoReload = GetBoolean(StrName, StrValue)

            ' Palette
            Case "/palette.importpngforceaddcolors" : Cfg_Palette_Import_PNG_Force_Add_Colors = GetBoolean(StrName, StrValue)
            Case "/palette.reservedcolors" : Cfg_Palette_ReservedColors = GetNumber(StrName, StrValue, 0, 24)

            ' Log
            Case "/log.level" : Cfg_LogLevel = CType(GetNumber(StrName, StrValue, ZTStudioLogLevel.None, ZTStudioLogLevel.Trace), ZTStudioLogLevel)
            Case "/log.file" : MdlZTStudio.SetLogFile(StrValue)

            ' Not remembered but can be supplied:
            Case "/extra.colorquantization" : Cfg_Palette_Quantization = GetBoolean(StrName, StrValue)
            Case "/extra.offsetx" : IntExtraOffsetX = GetNumber(StrName, StrValue, Short.MinValue, Short.MaxValue)
            Case "/extra.offsety" : IntExtraOffsetY = GetNumber(StrName, StrValue, Short.MinValue, Short.MaxValue)
            Case "/extra.destination" : StrExtraDestination = StrValue
            Case "/extra.comparewith" : StrExtraCompareWith = StrValue

            Case Else
                Throw New ArgumentException("Unknown argument: " & StrName)

        End Select

    End Sub

    ''' <summary>
    ''' Reads a number
    ''' </summary>
    Private Function GetNumber(StrName As String, StrValue As String, IntMinimum As Integer, IntMaximum As Integer) As Integer

        Dim IntValue As Integer

        If Integer.TryParse(StrValue, IntValue) = False OrElse IntValue < IntMinimum OrElse IntValue > IntMaximum Then
            Throw New ArgumentException("Invalid value '" & StrValue & "' for " & StrName & ". It should be a number from " & IntMinimum & " to " & IntMaximum & ".")
        End If

        Return IntValue

    End Function

    ''' <summary>
    ''' Reads a setting which is on (1) or off (0)
    ''' </summary>
    Private Function GetBoolean(StrName As String, StrValue As String) As Byte
        Return CByte(GetNumber(StrName, StrValue, 0, 1))
    End Function

End Module

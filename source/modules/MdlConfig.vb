Imports System.IO

''' <summary>
''' Contains methods related to ZT Studio's configuration
''' </summary>
Module MdlConfig

    Private ReadOnly Property StrSettingsFile As String
        Get
            Return Path.GetFullPath(Application.StartupPath) & "\settings.cfg"
        End Get
    End Property

    ''' <summary>
    ''' Reads a number. If it's missing, invalid or out of range, the default or the closest valid value is used.
    ''' An older settings.cfg does not contain newer settings, and one wrong value should not prevent ZT Studio from starting.
    ''' </summary>
    ''' <param name="StrSection">Section</param>
    ''' <param name="StrKey">Key</param>
    ''' <param name="IntDefault">Default value</param>
    ''' <param name="IntMinimum">Lowest valid value</param>
    ''' <param name="IntMaximum">Highest valid value</param>
    Private Function ReadNumber(StrSection As String, StrKey As String, IntDefault As Integer, IntMinimum As Integer, IntMaximum As Integer) As Integer

        Dim StrValue As String = IniRead(StrSettingsFile, StrSection, StrKey, IntDefault.ToString())
        Dim IntValue As Integer

        If Integer.TryParse(StrValue, IntValue) = False Then
            MdlZTStudio.Log(ZTStudioLogLevel.Information, "MdlConfig", "Load", "Invalid value '" & StrValue & "' for " & StrKey & " in settings.cfg. Using " & IntDefault & ".")
            Return IntDefault
        End If

        Return Math.Max(IntMinimum, Math.Min(IntMaximum, IntValue))

    End Function

    ''' <summary>
    ''' Initializes the configuration settings, read from the .INI file
    ''' </summary>
    Sub Load()

        ' This tasks reads all settings from the .INI-file.
        ' For an explanation of these parameters: check MdlSettings.vb

        Try

            ' First, since it determines what is logged below
            Cfg_LogLevel = CType(ReadNumber("debugging", "logLevel", ZTStudioLogLevel.Information, ZTStudioLogLevel.None, ZTStudioLogLevel.Trace), ZTStudioLogLevel)

            If File.Exists(StrSettingsFile) = False Then

                Dim StrErrorMessage As String = "" &
                    "ZT Studio is missing the settings.cfg file." & vbCrLf &
                    "It should be in the same folder as ZTStudio.exe" & vbCrLf & vbCrLf &
                    "Get the file at:" & vbCrLf &
                    Cfg_GitHub_URL

                MdlZTStudio.HandledError("MdlConfig", "Load", StrErrorMessage, True, Nothing, ZTStudioErrorCategory.Config)

            End If

            ' Preview
            Cfg_Grid_BackGroundColor = Color.FromArgb(ReadNumber("preview", "bgColor", Color.White.ToArgb(), Integer.MinValue, Integer.MaxValue))
            Cfg_Grid_ForeGroundColor = Color.FromArgb(ReadNumber("preview", "fgColor", Color.Black.ToArgb(), Integer.MinValue, Integer.MaxValue))
            Cfg_Grid_NumPixels = ReadNumber("preview", "numPixels", 256, 64, 2048)
            Cfg_Grid_FootPrintX = CByte(ReadNumber("preview", "footPrintX", 2, 1, 50))
            Cfg_Grid_FootPrintY = CByte(ReadNumber("preview", "footPrintY", 2, 1, 50))

            ' The zoom level was never used before, but the settings file contained a factor (1) instead of a percentage.
            Cfg_Grid_Zoom = ReadNumber("preview", "zoom", 100, 1, 800)
            If Cfg_Grid_Zoom <= 8 Then
                Cfg_Grid_Zoom *= 100
            End If

            ' Paths. An empty/missing path is handled by CheckPaths()
            Cfg_Path_Root = IniRead(StrSettingsFile, "paths", "root", "")
            Cfg_Path_RecentPNG = IniRead(StrSettingsFile, "paths", "recentPNG", "")
            Cfg_Path_RecentZT1 = IniRead(StrSettingsFile, "paths", "recentZT1", "")
            Cfg_Path_ColorPals8 = IniRead(StrSettingsFile, "paths", "pal8", "")
            Cfg_Path_ColorPals16 = IniRead(StrSettingsFile, "paths", "pal16", "")

            ' Export (PNG)
            Cfg_Export_PNG_CanvasSize = ReadNumber("exportOptions", "pngCrop", 0, 0, 3)
            Cfg_Export_PNG_RenderBGZT1 = CByte(ReadNumber("exportOptions", "pngRenderExtraGraphic", 0, 0, 1))
            Cfg_Export_PNG_RenderBGFrame = CByte(ReadNumber("exportOptions", "pngRenderExtraFrame", 1, 0, 1))
            Cfg_Export_PNG_TransparentBG = CByte(ReadNumber("exportOptions", "pngRenderTransparentBG", 0, 0, 1))
            Cfg_Export_PNG_Indexed = CByte(ReadNumber("exportOptions", "pngIndexed", 0, 0, 1))
            Cfg_Export_PNG_WriteInfo = CByte(ReadNumber("exportOptions", "pngWriteInfo", 0, 0, 1))

            ' Export (ZT1)
            Cfg_Export_ZT1_Ani = CByte(ReadNumber("exportOptions", "zt1Ani", 1, 0, 1))
            Cfg_Export_ZT1_AlwaysAddZTAFBytes = CByte(ReadNumber("exportOptions", "zt1AlwaysAddZTAFBytes", 0, 0, 1))

            ' Convert ( ZT1 <=> PNG, other way around )
            Cfg_Convert_StartIndex = ReadNumber("conversionOptions", "pngFilesIndex", 0, 0, 1)
            Cfg_Convert_DeleteOriginal = CByte(ReadNumber("conversionOptions", "deleteOriginal", 1, 0, 1))
            Cfg_Convert_Overwrite = CByte(ReadNumber("conversionOptions", "overwrite", 1, 0, 1))
            Cfg_Convert_SharedPalette = CByte(ReadNumber("conversionOptions", "sharedPalette", 1, 0, 1))
            Cfg_Convert_FileNameDelimiter = IniRead(StrSettingsFile, "conversionOptions", "fileNameDelimiter", "_")

            ' Frame editing
            Cfg_Editor_RotFix_IndividualFrame = CByte(ReadNumber("editing", "individualRotationFix", 0, 0, 1))
            Cfg_Editor_KeepSharedPalette = CByte(ReadNumber("editing", "keepSharedPalette", 0, 0, 1))
            Cfg_Editor_AutoReload = CByte(ReadNumber("editing", "autoReload", 1, 0, 1))
            Cfg_Frame_DefaultAnimSpeed = ReadNumber("editing", "animationSpeed", 125, 1, 1000)

            ' Palette
            Cfg_Palette_Import_PNG_Force_Add_Colors = CByte(ReadNumber("palette", "importPNGForceAddColors", 0, 0, 1))
            Cfg_Palette_ReservedColors = ReadNumber("palette", "reservedColors", 0, 0, 24)

        Catch ex As Exception
            MdlZTStudio.HandledError("MdlConfig", "Load", "Error while processing ZT Studio Settings", True, ex, ZTStudioErrorCategory.Config)
        End Try

    End Sub

    ''' <summary>
    ''' Checks the paths in the settings, after the command line arguments were processed.
    ''' Shows the Settings window if the root folder does not exist.
    ''' </summary>
    Public Sub CheckPaths()

        ' The default color palettes are in the same folder as ZT Studio
        If Directory.Exists(Cfg_Path_ColorPals8) = False Then
            Cfg_Path_ColorPals8 = Path.GetFullPath(Application.StartupPath) & "\pal8"
        End If
        If Directory.Exists(Cfg_Path_ColorPals16) = False Then
            Cfg_Path_ColorPals16 = Path.GetFullPath(Application.StartupPath) & "\pal16"
        End If

        ' Only now should the objects be created, if they don't exist yet
        ' 20190817: wait, there were no conditions here. So on saving settings, editorGraphic and editorBgGraphic were reset?
        If IsNothing(EditorGraphic) = True Then
            EditorGraphic = New ClsGraphic(Nothing) ' The ClsGraphic object
        End If
        If IsNothing(EditorBgGraphic) = True Then
            EditorBgGraphic = New ClsGraphic(Nothing) ' The background graphic, e.g. toy
        End If

        ' Now, if our path is no longer valid, pop up 'Settings'-window automatically
        If Directory.Exists(Cfg_Path_Root) = False Then

            If BlnUnattended = True Then
                Throw New ArgumentException("The root folder '" & Cfg_Path_Root & "' does not exist. Use /paths.root to specify another one.")
            End If

            ' But let's give some suggestions.
            Cfg_Path_Root = Path.GetFullPath(Application.StartupPath)
            FrmSettings.ShowDialog()

        Else
            Cfg_Path_Root = Path.GetFullPath(Cfg_Path_Root).TrimEnd("\"c)
        End If

        ' No recent paths yet, or no longer valid? The path for PNG files is a folder.
        If File.Exists(Cfg_Path_RecentPNG) = False And Directory.Exists(Cfg_Path_RecentPNG) = False Then
            Cfg_Path_RecentPNG = Cfg_Path_Root
        End If
        If File.Exists(Cfg_Path_RecentZT1) = False And Directory.Exists(Cfg_Path_RecentZT1) = False Then
            Cfg_Path_RecentZT1 = Cfg_Path_Root
        End If

    End Sub

    ''' <summary>
    ''' Saves configuration to .INI file
    ''' </summary>
    Public Sub Write()

        ' This tasks writes all settings to the .ini-file.
        ' For an explanation of these parameters: check MdlSettings.vb

        Try

            Dim StrFile As String = StrSettingsFile

            ' Preview
            IniWrite(StrFile, "preview", "bgColor", Cfg_Grid_BackGroundColor.ToArgb().ToString())
            IniWrite(StrFile, "preview", "fgColor", Cfg_Grid_ForeGroundColor.ToArgb().ToString())
            IniWrite(StrFile, "preview", "numPixels", Cfg_Grid_NumPixels.ToString())
            IniWrite(StrFile, "preview", "zoom", Cfg_Grid_Zoom.ToString())
            IniWrite(StrFile, "preview", "footPrintX", Cfg_Grid_FootPrintX.ToString())
            IniWrite(StrFile, "preview", "footPrintY", Cfg_Grid_FootPrintY.ToString())

            ' Paths
            IniWrite(StrFile, "paths", "root", Cfg_Path_Root)
            IniWrite(StrFile, "paths", "recentPNG", Cfg_Path_RecentPNG)
            IniWrite(StrFile, "paths", "recentZT1", Cfg_Path_RecentZT1)
            IniWrite(StrFile, "paths", "pal8", GetPalettePath(Cfg_Path_ColorPals8, "pal8"))
            IniWrite(StrFile, "paths", "pal16", GetPalettePath(Cfg_Path_ColorPals16, "pal16"))

            ' Export PNG (frames)
            IniWrite(StrFile, "exportOptions", "pngCrop", Cfg_Export_PNG_CanvasSize.ToString())
            IniWrite(StrFile, "exportOptions", "pngRenderExtraFrame", Cfg_Export_PNG_RenderBGFrame.ToString())
            IniWrite(StrFile, "exportOptions", "pngRenderExtraGraphic", Cfg_Export_PNG_RenderBGZT1.ToString())
            IniWrite(StrFile, "exportOptions", "pngRenderTransparentBG", Cfg_Export_PNG_TransparentBG.ToString())
            IniWrite(StrFile, "exportOptions", "pngIndexed", Cfg_Export_PNG_Indexed.ToString())
            IniWrite(StrFile, "exportOptions", "pngWriteInfo", Cfg_Export_PNG_WriteInfo.ToString())

            ' Export ZT1 (entire graphic)
            IniWrite(StrFile, "exportOptions", "zt1Ani", Cfg_Export_ZT1_Ani.ToString())
            IniWrite(StrFile, "exportOptions", "zt1AlwaysAddZTAFBytes", Cfg_Export_ZT1_AlwaysAddZTAFBytes.ToString())

            ' Convert options ( ZT1 <=> PNG )
            IniWrite(StrFile, "conversionOptions", "pngFilesIndex", Cfg_Convert_StartIndex.ToString())
            IniWrite(StrFile, "conversionOptions", "deleteOriginal", Cfg_Convert_DeleteOriginal.ToString())
            IniWrite(StrFile, "conversionOptions", "overwrite", Cfg_Convert_Overwrite.ToString())
            IniWrite(StrFile, "conversionOptions", "sharedPalette", Cfg_Convert_SharedPalette.ToString())
            IniWrite(StrFile, "conversionOptions", "fileNameDelimiter", Cfg_Convert_FileNameDelimiter)

            ' Frame editing
            IniWrite(StrFile, "editing", "individualRotationFix", Cfg_Editor_RotFix_IndividualFrame.ToString())
            IniWrite(StrFile, "editing", "keepSharedPalette", Cfg_Editor_KeepSharedPalette.ToString())
            IniWrite(StrFile, "editing", "autoReload", Cfg_Editor_AutoReload.ToString())
            IniWrite(StrFile, "editing", "animationSpeed", Cfg_Frame_DefaultAnimSpeed.ToString())

            ' Palette
            IniWrite(StrFile, "palette", "importPNGForceAddColors", Cfg_Palette_Import_PNG_Force_Add_Colors.ToString())
            IniWrite(StrFile, "palette", "reservedColors", Cfg_Palette_ReservedColors.ToString())

            ' Debugging
            IniWrite(StrFile, "debugging", "logLevel", CInt(Cfg_LogLevel).ToString())

        Catch ex As Exception
            ' For example a locked or read-only settings.cfg
            MdlZTStudio.HandledError("MdlConfig", "Write", "Error while writing ZT Studio Settings", False, ex, ZTStudioErrorCategory.Config)
        End Try

    End Sub

    ''' <summary>
    ''' The default folder is not stored, so ZT Studio can be moved to another folder.
    ''' </summary>
    Private Function GetPalettePath(StrPath As String, StrDefault As String) As String
        Return If(StrPath.Equals(Path.GetFullPath(Application.StartupPath) & "\" & StrDefault, StringComparison.OrdinalIgnoreCase), "", StrPath)
    End Function

End Module

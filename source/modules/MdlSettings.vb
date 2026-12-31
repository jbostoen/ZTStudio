Option Explicit On

Imports System
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Windows.Forms
Module MdlSettings

    <DllImport("kernel32", EntryPoint:="WritePrivateProfileStringW", CharSet:=CharSet.Unicode, ExactSpelling:=True, SetLastError:=True)>
    Private Function WritePrivateProfileString(StrSection As String, StrKey As String, StrValue As String, StrFileName As String) As Integer
    End Function

    <DllImport("kernel32", EntryPoint:="GetPrivateProfileStringW", CharSet:=CharSet.Unicode, ExactSpelling:=True)>
    Private Function GetPrivateProfileString(StrSection As String, StrKey As String, StrDefault As String, SbValue As StringBuilder, IntSize As Integer, StrFileName As String) As Integer
    End Function

    Public EditorGraphic As ClsGraphic             ' The ClsGraphic object we use.
    Public EditorBgGraphic As ClsGraphic           ' The background graphic, e.g. toy
    Public EditorFrame As ClsFrame                 ' The ClsFrame we are currently viewing/editing
    Public BlnTaskRunning As Boolean = False          ' Prevents certain UI updates if a task is running
    Public BlnBatchOperationRunning As Boolean = False ' Set around the per-file loop of a batch operation (folder conversion/offset fix). While true, HandledError/UnhandledError skip the blocking dialog and the fatal End, and instead raise so the batch loop can log the failure and continue with the next file.
    Public BlnUnattended As Boolean = False ' Set if an action was specified on the command line. No windows are shown.

    ' BlnBatchOperationRunning/BlnTaskRunning/Cfg_Path_Root (see issue #67): batch operations run on
    ' a background thread (Task.Run, issue #48), so these are read there while also being read/written
    ' on the UI thread elsewhere. This is safe today WITHOUT extra locking only because of how batches
    ' are launched: FrmBatchConversion/FrmBatchOffsetFix are always shown via ShowDialog(Me), which
    ' blocks all other interaction with FrmMain (including reaching Settings, which is where
    ' Cfg_Path_Root can be changed) for the whole time a batch can be running, and both dialogs also
    ' disable their own controls (including FrmBatchConversion's own Settings button) while running.
    ' If a batch is ever made launchable in a non-modal way, or a batch dialog stops disabling its
    ' controls while running, this invariant breaks and these would need real synchronization
    ' (SyncLock/Interlocked), similar to the guard already around MdlZTStudio.Log's file writes.

    Public Cfg_Grid_BackGroundColor As Color = Color.White ' The default background color?
    Public Cfg_Grid_ForeGroundColor As Color = Color.Black ' The default foreground color for the grid lines?

    Public Cfg_Grid_NumPixels As Integer = 256 ' 256 - The maximum number of pixels
    Public Cfg_Grid_Zoom As Integer = 100 ' Zoom level in the main window, as a percentage

    Public Cfg_Path_Root As String = "C:\Program Files (x86)\Microsoft Games\Zoo Tycoon" ' Default location of our project folder. The user should select a <root>folder with contents similar to <root>/animals/ibex/m/
    Public Cfg_Path_ColorPals8 As String = "" ' Location of color palettes (for color replacement) - 8 shades
    Public Cfg_Path_ColorPals16 As String = "" ' Location of color palettes (for color replacement) - 16 shades

    ' Export
    Public Cfg_Export_PNG_RenderBGFrame As Byte = 1 ' If a background frame is present: should it be rendered in all PNG output files (or separately?)
    Public Cfg_Export_PNG_CanvasSize As Integer = 0 ' Should the PNG be the size (height/width) of the canvas, or cropped? 
    Public Cfg_Export_PNG_RenderBGZT1 As Byte = 0 ' If a background ZT1 Graphic was chosen, should it be rendered in the PNG output files?
    Public Cfg_Export_PNG_TransparentBG As Byte = 0 ' 0 = use ZT Studio background color; 1 = write transparent color
    Public Cfg_Export_PNG_Indexed As Byte = 0 ' Should the PNG files contain the color palette of the graphic? Keeps the index of each color.
    Public Cfg_Export_PNG_WriteInfo As Byte = 0 ' Should a text file (.nfo) be created? Contains the speed, palette and the position of each frame. Used when converting back to a ZT1 Graphic.


    ' Write ZT1
    Public Cfg_Export_ZT1_Ani As Byte = 1 ' Try to generate an .ani file
    Public Cfg_Export_ZT1_AlwaysAddZTAFBytes As Byte = 0 ' Should we add ZTAF-bytes even for a simple object? 


    ' Convert
    Public Cfg_Convert_DeleteOriginal As Byte = 1 ' Should the original image(s) be deleted upon conversion?
    Public Cfg_Convert_Overwrite As Byte = 1 ' Should we overwrite existing files?
    Public Cfg_Convert_StartIndex As Integer = 0 ' Does the index start at for example N_0000.png or N_0001.png ?
    Public Cfg_Convert_SharedPalette As Byte = 1 ' Do we (try to) share a color palette?
    Public Cfg_Convert_FileNameDelimiter As String = "_" ' The file name delimiter. eg _ in NE_0000.png

    ' Frame
    Public Cfg_Editor_RotFix_IndividualFrame As Byte = 0 ' determines whether we are fixing the position of an object in 1 frame or in the entire graphic
    Public Cfg_Frame_DefaultAnimSpeed As Integer = 125 ' Default animation speed
    Public Cfg_Editor_KeepSharedPalette As Byte = 0 ' Set to 1 to keep using a shared color palette when saving a graphic in the main window, instead of creating a separate one
    Public Cfg_Editor_AutoReload As Byte = 1 ' Reload the graphic in the main window if another program changes it


    ' Palette
    Public Cfg_Palette_Quantization As Byte = 0 ' Set to 1 to allow quantization
    Public Cfg_Palette_Import_PNG_Force_Add_Colors As Byte = 0 ' Set to 1 to force duplicate colors to be processed (recommended after recolors - some colors, especially when making things brighter or darker, may end up the same.)
    Public Cfg_Palette_ReservedColors As Integer = 0 ' Number of colors at the end of the palette which can be replaced in the game (8, 16 or 24). Never used for other colors.


    ' Grid
    Public Cfg_Grid_FootPrintX As Byte = 2 ' the X-footprint in Zoo Tycoon.
    Public Cfg_Grid_FootPrintY As Byte = 2 ' the Y-footprint in Zoo Tycoon.


    ' Recent files
    Public Cfg_Path_RecentZT1 As String = "" ' Most recent path to select a ZT1 Graphic (file!)
    Public Cfg_Path_RecentPNG As String = "" ' Most recent path to select a PNG graphic (file!)


    ' GitHub
    Public Cfg_GitHub_URL As String = "https://github.com/jbostoen/ZTStudio"

    ' Debugging
    Public Cfg_LogLevel As ZTStudioLogLevel = ZTStudioLogLevel.Information ' How much is written to the log file


    ' Todo:
    ' - on load png frame (either UI or conversion): check max size. = 00 00 ? = 256 + 256 ?

    ' - move over pixel, get color. then find the color index in a palette.
    ' - render and save all frames in an animation. Suggest name pattern.
    ' - allow crop to image (to either relevant pixels in frame, or graphic's relevant pixels)



    ' - combine 2 different graphics?
    ' -- eg bounce (guest) + bounce (object)
    ' -- eg swing (guest) + swing (object)
    ' -- ringtoss (guest) + ringtoss (object)


    ' cachedfame <=> writeFrame()




    'Public Sub DoubleBuffered(ByVal Obj As Object, ByVal setting As Boolean)
    'Dim ObjType As Type = Obj.[GetType]()
    'Dim pi As PropertyInfo = ObjType.GetProperty("DoubleBuffered", BindingFlags.Instance Or BindingFlags.NonPublic)
    '    pi.SetValue(Obj, setting, Nothing)
    'End Sub



    Public Function IniWrite(ByVal iniFileName As String, ByVal Section As String, ByVal ParamName As String, ByVal ParamVal As String) As Integer

        Dim Result As Integer = WritePrivateProfileString(Section, ParamName, ParamVal, iniFileName)

        ' WritePrivateProfileString returns 0 on failure (e.g. iniFileName is read-only/locked, or
        ' its directory doesn't exist) - a Win32 API failure, not a .NET exception, so it was
        ' previously silently ignored: a failed settings save had no error and no log entry, which
        ' undercut the point of the structured logging added for issues #43/#44/#49. Logged rather
        ' than shown as a dialog, since IniWrite is called from many places, including from a
        ' background batch thread.
        If Result = 0 Then
            MdlZTStudio.LogError("MdlSettings", "IniWrite", "Failed to write '" & ParamName & "' to section '" & Section & "' in '" & iniFileName & "'.")
        End If

        Return Result

    End Function

    ' Buffer size for GetPrivateProfileString - any value read from settings.cfg longer than this is
    ' silently truncated. Named so it's clear this is a deliberate (if generous) fixed limit, not an
    ' arbitrary literal.
    Private Const IntIniReadBufferSize As Integer = 1024

    Public Function IniRead(ByVal IniFileName As String, ByVal Section As String, ByVal ParamName As String, ByVal ParamDefault As String) As String

        Dim SbValue As New StringBuilder(IntIniReadBufferSize)
        GetPrivateProfileString(Section, ParamName, ParamDefault, SbValue, SbValue.Capacity, IniFileName)
        Return SbValue.ToString()

    End Function


End Module

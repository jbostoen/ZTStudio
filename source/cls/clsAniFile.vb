Imports System.IO

''' <summary>
''' ClsAniFile manages information about the .ani file.
''' This file contains info about offsets.
''' </summary>
Public Class ClsAniFile

    ' Number of numbered views ("1" through this value) that identify a "paths" graphic in
    ' CreateAniConfig(). Named so this isn't a bare literal both in the detection check and the
    ' loop that generates the view list.
    Private Const IntPathViewCount As Integer = 20

    ' The .ani file is mostly used for icons in ZT1.
    ' Every graphic, with 1 or multiple views (N, NE, NW, SE, SW, S, E, ...) has one .ani-file.
    ' It contains a header, [Animation]
    ' It contains a dir line for each directory in the path (eg objects/bamboo/idle => objects, bamboo, idle )
    ' It contains an animation line for each view for this graphic ( N, NE, NW, SE, SW, S, E ...)
    ' How the order is defined, is unclear for most part - for now.
    ' It contains x0, y0 coordinates and x1, y1 coordinates.
    ' Those seem to define the upper left and bottom right pixels, defining the maximum canvas size, 
    ' for all graphics belonging to this 'object' (consider anything: guests, staff, animals, objects, paths ... )


    Private Ani_X0 As Integer = 0 ' canvas: top left
    Private Ani_Y0 As Integer = 0 ' canvas: top left
    Private Ani_X1 As Integer = 0 ' canvas: bottom right
    Private Ani_Y1 As Integer = 0 ' canvas: bottom right

    Private Ani_RelativeDirectories As New List(Of String) ' lists the directories in the relative location to this file
    Private Ani_Views As New List(Of String) ' lists the Views in this file

    Private ani_FileName As String = "" ' filename of .ani-file

    ''' <summary>
    ''' Offset (X) of top left pixel
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property X0 As Integer
        Get
            Return ani_x0
        End Get
        Set(value As Integer)
            ani_x0 = value
        End Set
    End Property

    ''' <summary>
    ''' Offset (X) of bottom right pixel
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property X1 As Integer
        Get
            Return ani_x1

        End Get
        Set(value As Integer)
            ani_x1 = value
        End Set
    End Property

    ''' <summary>
    ''' Offset (Y) of top left pixel
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property Y0 As Integer
        Get
            Return ani_y0
        End Get
        Set(value As Integer)
            ani_y0 = value
        End Set
    End Property

    ''' <summary>
    ''' Offset (Y) of bottom right pixel
    ''' </summary>
    ''' <returns>Integer</returns>
    Public Property Y1 As Integer
        Get
            Return ani_y1
        End Get
        Set(value As Integer)
            ani_y1 = value
        End Set
    End Property

    ''' <summary>
    ''' List of directories (tree structure) relative to root
    ''' </summary>
    ''' <returns></returns>
    Public Property RelativeDirectories As List(Of String)
        Get
            Return Ani_RelativeDirectories
        End Get
        Set(value As List(Of String))
            Ani_RelativeDirectories = value
        End Set
    End Property

    ''' <summary>
    ''' List of all views 
    ''' </summary>
    ''' <returns></returns>
    Public Property Views As List(Of String)
        Get
            Return ani_views
        End Get
        Set(value As List(Of String))
            ani_views = value
        End Set
    End Property

    ''' <summary>
    ''' Filename of the .ani file
    ''' </summary>
    ''' <returns>String</returns>
    Public Property FileName As String
        Get
            Return ani_fileName
        End Get
        Set(value As String)
            ani_fileName = value
        End Set
    End Property

    ' Functions. 

    ''' <summary>
    ''' File name of the .ani file for the graphics in a folder: [folder path] \ [folder name] .ani
    ''' </summary>
    ''' <param name="StrFolder">Folder</param>
    Public Shared Function GetFileName(StrFolder As String) As String
        Return StrFolder & "\" & Path.GetFileName(StrFolder) & ".ani"
    End Function

    ''' <summary>
    ''' Writes a .ani file, based on the info in this object. Nothing is written if there are no views.
    ''' </summary>
    ''' <param name="StrFileName">Destination filename</param>
    Public Sub Write(Optional StrFileName As String = Nothing)

        If Not IsNothing(StrFileName) Then
            Me.FileName = StrFileName
        End If

        If Me.Views.Count = 0 Or Me.RelativeDirectories.Count = 0 Then
            Exit Sub
        End If

        Dim SbAni As New Text.StringBuilder()
        SbAni.AppendLine("[animation]")

        ' Write out dirs
        For IntDirIndex As Integer = 0 To Me.RelativeDirectories.Count - 1
            SbAni.AppendLine("dir" & IntDirIndex & " = " & Me.RelativeDirectories(IntDirIndex))
        Next

        ' Write out views
        For Each StrView As String In Me.Views
            SbAni.AppendLine("animation = " & StrView)
        Next

        ' Now, the coordinates
        SbAni.AppendLine("x0 = " & Me.X0)
        SbAni.AppendLine("y0 = " & Me.Y0)
        SbAni.AppendLine("x1 = " & Me.X1)
        SbAni.AppendLine("y1 = " & Me.Y1)

        MdlFormat.WriteFile(Me.FileName, Text.Encoding.ASCII.GetBytes(SbAni.ToString()))

    End Sub

    ''' <summary>
    ''' Reads a .ani file
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    Public Shared Function Read(StrFileName As String) As ClsAniFile

        Dim ObjAniFile As New ClsAniFile(StrFileName)

        For Each StrLine As String In File.ReadAllLines(StrFileName)

            Dim IntSeparator As Integer = StrLine.IndexOf("="c)
            If IntSeparator < 1 Then
                Continue For
            End If

            Dim StrKey As String = StrLine.Substring(0, IntSeparator).Trim().ToLower()
            Dim StrValue As String = StrLine.Substring(IntSeparator + 1).Trim()
            Dim IntValue As Integer = 0
            Integer.TryParse(StrValue, IntValue)

            Select Case StrKey
                Case "animation" : ObjAniFile.Views.Add(StrValue, False)
                Case "x0" : ObjAniFile.X0 = IntValue
                Case "y0" : ObjAniFile.Y0 = IntValue
                Case "x1" : ObjAniFile.X1 = IntValue
                Case "y1" : ObjAniFile.Y1 = IntValue
                Case Else
                    If StrKey.StartsWith("dir") = True Then
                        ObjAniFile.RelativeDirectories.Add(StrValue, False)
                    End If
            End Select

        Next

        Return ObjAniFile

    End Function

    ''' <summary>
    ''' <para>Tries to find out which views there are, based on the files in the folder of the .ani file.</para>
    ''' <para>- N                 icons</para>
    ''' <para>- N/H/S/G           user interface buttons</para>
    ''' <para>- NE/NW/SE/SW       objects</para>
    ''' <para>- N/NE/E/SE/S       animals, guests, staff...</para>
    ''' <para>- 1-20              paths</para>
    ''' </summary>
    ''' <param name="StrPath">Folder</param>
    ''' <returns>Array of views. Empty if they are not recognized.</returns>
    Public Shared Function GetViews(StrPath As String) As String()

        ' A set which contains another one goes first
        Dim LstViewSets As New Generic.List(Of String()) From {
            New String() {"N", "NE", "E", "SE", "S"},
            New String() {"NE", "SE", "SW", "NW"},
            New String() {"N", "H", "S", "G"},
            New String() {"N"},
            Enumerable.Range(1, IntPathViewCount).Select(Function(i) i.ToString()).ToArray()
        }

        For Each ArrViews As String() In LstViewSets
            If ArrViews.All(Function(v) File.Exists(StrPath & "\" & v)) = True Then
                Return ArrViews
            End If
        Next

        Return New String() {}

    End Function

    ''' <summary>
    ''' This sub tries to create a .ani-file. It does so based on the offsets of graphics it detects.
    ''' This is experimental, but it should work for the majority of graphics.
    ''' </summary>
    ''' <param name="StrFileName">Destination filename</param>
    Public Sub CreateAniConfig(Optional StrFileName As String = Nothing)

        If Not IsNothing(StrFileName) Then
            Me.FileName = StrFileName.Replace("/", "\")
        End If

        Dim StrPath As String = Path.GetFullPath(Path.GetDirectoryName(Me.FileName))
        Dim StrRoot As String = Cfg_Path_Root.TrimEnd("\"c) & "\"

        If StrPath.StartsWith(StrRoot, StringComparison.OrdinalIgnoreCase) = False Then
            MdlZTStudio.Log(ZTStudioLogLevel.Information, Me.GetType().FullName, "CreateAniConfig", "No .ani file created: '" & StrPath & "' is not a folder in the root folder.")
            Exit Sub
        End If

        ' Set dirs and views. If this function is called multiple times, it won't do any harm.
        Me.RelativeDirectories.Clear(False)
        Me.RelativeDirectories.AddRange(StrPath.Substring(StrRoot.Length).Split("\"c), False)
        Me.Views.Clear(False)
        Me.Views.AddRange(GetViews(StrPath), False)

        ' For instance, if one graphic (SE) is used for 4 sides, ZTStudio will NOT recognize it and do nothing.
        If Me.Views.Count = 0 Then
            MdlZTStudio.Log(ZTStudioLogLevel.Information, Me.GetType().FullName, "CreateAniConfig", "No .ani file created: the views in '" & StrPath & "' are not recognized.")
            Exit Sub
        End If

        Me.X0 = 0
        Me.Y0 = 0
        Me.X1 = 0
        Me.Y1 = 0

        ' Only the size and offsets of each frame matter. There is no need to render them.
        For Each StrView As String In Me.Views

            Dim ArrBytes As Byte() = File.ReadAllBytes(StrPath & "\" & StrView)

            For Each IntPosition As Integer In MdlFormat.ParseGraphic(ArrBytes).FramePositions

                Dim IntHeight As Integer = MdlFormat.ReadUInt16(ArrBytes, IntPosition) And &H7FFF
                Dim IntWidth As Integer = MdlFormat.ReadUInt16(ArrBytes, IntPosition + 2)

                If IntHeight = 0 Or IntWidth = 0 Then
                    Continue For
                End If

                ' Passes the bamboo.ani-test
                Dim IntTop As Integer = -MdlFormat.ReadInt16(ArrBytes, IntPosition + 4)
                Dim IntLeft As Integer = -MdlFormat.ReadInt16(ArrBytes, IntPosition + 6)
                Me.X0 = Math.Min(Me.X0, IntLeft)
                Me.Y0 = Math.Min(Me.Y0, IntTop)
                Me.X1 = Math.Max(Me.X1, IntLeft + IntWidth)
                Me.Y1 = Math.Max(Me.Y1, IntTop + IntHeight)

            Next
        Next

        Me.Write()

    End Sub

    Public Sub New(StrFileName As String)
        Me.FileName = StrFileName
    End Sub

End Class

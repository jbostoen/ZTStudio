Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>
''' The PNG files which will become the frames of one ZT1 Graphic, for example NE_0000.png, NE_0001.png and NE_extra.png
''' </summary>
Public Class ClsPngSet

    Public GraphicFileName As String ' Path of the ZT1 Graphic, for example objects\bamboo\idle\NE
    Public Frames As New SortedDictionary(Of Integer, String) ' Number in the file name, file name
    Public BackgroundFrame As String = vbNullString

    ''' <summary>
    ''' Finds all PNG sets in one folder (not in its subfolders)
    ''' </summary>
    ''' <param name="StrFolder">Folder</param>
    ''' <param name="LstUnused">Receives PNG files which do not follow the naming pattern. May be Nothing.</param>
    ''' <returns>PNG sets by lower case name of the graphic, for example "ne"</returns>
    Public Shared Function Find(StrFolder As String, Optional LstUnused As Generic.List(Of String) = Nothing) As Dictionary(Of String, ClsPngSet)

        Dim DictSets As New Dictionary(Of String, ClsPngSet)
        Dim ObjPattern As New Regex("^(.+?)" & Regex.Escape(Cfg_Convert_FileNameDelimiter) & "(\d{4}|extra)\.png$", RegexOptions.IgnoreCase)

        For Each StrFileName As String In Directory.GetFiles(StrFolder, "*.png")

            Dim ObjMatch As Match = ObjPattern.Match(Path.GetFileName(StrFileName))

            If ObjMatch.Success = False Then
                If IsNothing(LstUnused) = False Then
                    LstUnused.Add(StrFileName)
                End If
                Continue For
            End If

            Dim StrName As String = ObjMatch.Groups(1).Value.ToLower()
            Dim StrFrame As String = ObjMatch.Groups(2).Value.ToLower()
            Dim ObjSet As ClsPngSet = Nothing

            If DictSets.TryGetValue(StrName, ObjSet) = False Then
                ObjSet = New ClsPngSet With {.GraphicFileName = Path.Combine(StrFolder, ObjMatch.Groups(1).Value)}
                DictSets.Add(StrName, ObjSet)
            End If

            If StrFrame = "extra" Then
                ObjSet.BackgroundFrame = StrFileName
            Else
                ObjSet.Frames(CInt(StrFrame)) = StrFileName
            End If

        Next

        Return DictSets

    End Function

    ''' <summary>
    ''' File name of the text file with details about these frames, written when they were exported
    ''' </summary>
    Public ReadOnly Property InfoFileName As String
        Get
            Return Me.GraphicFileName & MdlTasks.StrInfoExtension
        End Get
    End Property

    ''' <summary>
    ''' All files, in the order in which they should be added to the graphic
    ''' </summary>
    ''' <exception cref="InvalidDataException">The set is not complete</exception>
    Public Function GetFiles() As Generic.List(Of String)

        Dim StrPrefix As String = Path.GetFileName(Me.GraphicFileName) & Cfg_Convert_FileNameDelimiter

        If Me.Frames.Count = 0 Then
            Throw New InvalidDataException("There are no frames. The first one should be '" & StrPrefix & Cfg_Convert_StartIndex.ToString("0000") & ".png'.")
        End If

        Dim IntExpected As Integer = Cfg_Convert_StartIndex

        For Each IntFrame As Integer In Me.Frames.Keys
            If IntFrame <> IntExpected Then
                Throw New InvalidDataException("The numbers of the PNG files are not consecutive: expected '" & StrPrefix & IntExpected.ToString("0000") & ".png', but found '" & StrPrefix & IntFrame.ToString("0000") & ".png'." &
                    If(IntExpected = Cfg_Convert_StartIndex, " The number of the first file can be changed in the settings.", ""))
            End If
            IntExpected += 1
        Next

        Dim LstFiles As New Generic.List(Of String)(Me.Frames.Values)
        If Me.BackgroundFrame <> vbNullString Then
            LstFiles.Add(Me.BackgroundFrame)
        End If

        Return LstFiles

    End Function

End Class

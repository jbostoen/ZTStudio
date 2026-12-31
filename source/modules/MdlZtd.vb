Imports System.IO
Imports System.IO.Compression
Imports System.Threading

''' <summary>
''' Creates and extracts .ztd files. This is how the game stores its files: a .zip file with another extension.
''' </summary>
Module MdlZtd

    ''' <summary>
    ''' Source files and temporary files, which are not used by the game
    ''' </summary>
    Private ReadOnly ArrExcludedExtensions As String() = {".png", ".nfo", ".gpl", ".psd", ".xcf", ".blend", ".blend1", ".zip", ".ztd", ".log", ".bak", ".old", ".db", MdlFormat.StrTemporaryExtension}

    ''' <summary>
    ''' Creates a .ztd file which contains the files in a folder
    ''' </summary>
    ''' <param name="StrFolder">Folder. The paths in the .ztd file are relative to this folder.</param>
    ''' <param name="StrFileName">File name of the .ztd file</param>
    Public Function Create(StrFolder As String, StrFileName As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()

                Dim ObjResult As New ClsBatchResult("Create " & Path.GetFileName(StrFileName))
                Dim StrPrefix As String = Path.GetFullPath(StrFolder).TrimEnd("\"c) & "\"

                Dim LstFiles As Generic.List(Of String) = MdlBatch.EnumerateDirectoriesRecursive(StrFolder, True).
                    SelectMany(Function(d) Directory.GetFiles(d)).
                    Where(Function(f) ArrExcludedExtensions.Contains(Path.GetExtension(f).ToLower()) = False).ToList()

                If LstFiles.Count = 0 Then
                    Throw New InvalidOperationException("There are no files for the game in '" & StrFolder & "'.")
                End If

                ' The original file is only replaced if everything went well
                Dim StrTemporaryFileName As String = StrFileName & MdlFormat.StrTemporaryExtension

                Try

                    Using ObjStream As FileStream = File.Create(StrTemporaryFileName), ObjArchive As New ZipArchive(ObjStream, ZipArchiveMode.Create)

                        MdlBatch.Run(ObjResult, LstFiles, Function(f) f,
                            Function(StrSource As String) As String
                                ObjArchive.CreateEntryFromFile(StrSource, Path.GetFullPath(StrSource).Substring(StrPrefix.Length).Replace("\", "/"), CompressionLevel.Optimal)
                                Return Nothing
                            End Function,
                            False, ObjProgress, ObjCancellationToken)

                    End Using

                    If ObjResult.IsSuccess = True Then
                        File.Delete(StrFileName)
                        File.Move(StrTemporaryFileName, StrFileName)
                    Else
                        ObjResult.AddMessage("'" & StrFileName & "' was not created.")
                    End If

                Finally
                    File.Delete(StrTemporaryFileName)
                End Try

                Return ObjResult

            End Function)

    End Function

    ''' <summary>
    ''' Extracts a .ztd file
    ''' </summary>
    ''' <param name="StrFileName">File name of the .ztd file</param>
    ''' <param name="StrFolder">Destination folder</param>
    Public Function Extract(StrFileName As String, StrFolder As String, Optional ObjProgress As IProgress(Of Integer) = Nothing, Optional ObjCancellationToken As CancellationToken = Nothing) As Task(Of ClsBatchResult)

        Return MdlBatch.RunInBackground(
            Function()

                Dim ObjResult As New ClsBatchResult("Extract " & Path.GetFileName(StrFileName))
                Dim StrPrefix As String = Path.GetFullPath(StrFolder).TrimEnd("\"c) & "\"

                Using ObjArchive As ZipArchive = ZipFile.OpenRead(StrFileName)

                    ' Entries without name are folders
                    MdlBatch.Run(ObjResult, ObjArchive.Entries.Where(Function(e) e.Name <> "").ToList(), Function(e) e.FullName,
                        Function(ObjEntry As ZipArchiveEntry) As String

                            Dim StrDestination As String = Path.GetFullPath(StrPrefix & ObjEntry.FullName.Replace("/", "\"))

                            ' Never write outside the chosen folder
                            If StrDestination.StartsWith(StrPrefix, StringComparison.OrdinalIgnoreCase) = False Then
                                Throw New InvalidDataException("The path of this file is not valid.")
                            End If

                            If Cfg_Convert_Overwrite = 0 AndAlso File.Exists(StrDestination) = True Then
                                Return "The file already exists, and the settings do not allow to overwrite files."
                            End If

                            Directory.CreateDirectory(Path.GetDirectoryName(StrDestination))
                            ObjEntry.ExtractToFile(StrDestination, True)
                            Return Nothing

                        End Function,
                        False, ObjProgress, ObjCancellationToken)

                End Using

                Return ObjResult

            End Function)

    End Function

End Module

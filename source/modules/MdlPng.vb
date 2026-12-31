Option Explicit On

Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>
''' An image with color indexes and its palette, as stored in an indexed PNG file.
''' </summary>
Public Class ClsIndexedImage

    Public Width As Integer
    Public Height As Integer
    Public Pixels As Byte()
    Public Colors As Integer() ' ARGB values

End Class

''' <summary>
''' Reads and writes PNG files with a palette of 256 colors.
''' The .NET Framework converts such images to full color as soon as there is transparency, so the color indexes would be lost.
''' </summary>
Module MdlPng

    Private ReadOnly ArrSignature As Byte() = {&H89, &H50, &H4E, &H47, &HD, &HA, &H1A, &HA}
    Private ReadOnly ArrCrcTable As UInteger() = CreateCrcTable()

    Private Function CreateCrcTable() As UInteger()

        Dim ArrTable(255) As UInteger
        For IntIndex As Integer = 0 To 255
            Dim UIntValue As UInteger = CUInt(IntIndex)
            For IntBit As Integer = 0 To 7
                UIntValue = If((UIntValue And 1UI) = 1UI, &HEDB88320UI Xor (UIntValue >> 1), UIntValue >> 1)
            Next
            ArrTable(IntIndex) = UIntValue
        Next
        Return ArrTable

    End Function

    Private Sub WriteUInt32(ObjStream As Stream, UIntValue As UInteger)
        ObjStream.WriteByte(CByte(UIntValue >> 24))
        ObjStream.WriteByte(CByte((UIntValue >> 16) And &HFFUI))
        ObjStream.WriteByte(CByte((UIntValue >> 8) And &HFFUI))
        ObjStream.WriteByte(CByte(UIntValue And &HFFUI))
    End Sub

    ''' <summary>
    ''' A chunk is [length][type][contents][checksum of the type and the contents]
    ''' </summary>
    Private Sub WriteChunk(ObjStream As Stream, StrType As String, ArrContents As Byte())

        Dim ArrType As Byte() = Encoding.ASCII.GetBytes(StrType)
        Dim UIntCrc As UInteger = &HFFFFFFFFUI

        For Each BytValue As Byte In ArrType
            UIntCrc = ArrCrcTable(CInt((UIntCrc Xor BytValue) And &HFFUI)) Xor (UIntCrc >> 8)
        Next
        For Each BytValue As Byte In ArrContents
            UIntCrc = ArrCrcTable(CInt((UIntCrc Xor BytValue) And &HFFUI)) Xor (UIntCrc >> 8)
        Next

        WriteUInt32(ObjStream, CUInt(ArrContents.Length))
        ObjStream.Write(ArrType, 0, 4)
        ObjStream.Write(ArrContents, 0, ArrContents.Length)
        WriteUInt32(ObjStream, UIntCrc Xor &HFFFFFFFFUI)

    End Sub

    ''' <summary>
    ''' Writes an indexed PNG file. The first color is transparent.
    ''' </summary>
    ''' <param name="StrFileName">Destination file name</param>
    ''' <param name="ObjImage">Image</param>
    Public Sub WriteIndexed(StrFileName As String, ObjImage As ClsIndexedImage)

        Using ObjOutput As New MemoryStream()

            ObjOutput.Write(ArrSignature, 0, 8)

            Using ObjHeader As New MemoryStream()
                WriteUInt32(ObjHeader, CUInt(ObjImage.Width))
                WriteUInt32(ObjHeader, CUInt(ObjImage.Height))
                ' 8 bits per pixel, indexed color, default compression and filter method, not interlaced
                ObjHeader.Write(New Byte() {8, 3, 0, 0, 0}, 0, 5)
                WriteChunk(ObjOutput, "IHDR", ObjHeader.ToArray())
            End Using

            Dim ArrPalette(ObjImage.Colors.Length * 3 - 1) As Byte
            For IntIndex As Integer = 0 To ObjImage.Colors.Length - 1
                Dim ObjColor As Color = Color.FromArgb(ObjImage.Colors(IntIndex))
                ArrPalette(IntIndex * 3) = ObjColor.R
                ArrPalette(IntIndex * 3 + 1) = ObjColor.G
                ArrPalette(IntIndex * 3 + 2) = ObjColor.B
            Next
            WriteChunk(ObjOutput, "PLTE", ArrPalette)
            WriteChunk(ObjOutput, "tRNS", New Byte() {0})

            Using ObjData As New MemoryStream()

                ' zlib: [2 header bytes][compressed rows][Adler-32 checksum]
                ObjData.WriteByte(&H78)
                ObjData.WriteByte(&H9C)

                Dim ArrRows(ObjImage.Height * (ObjImage.Width + 1) - 1) As Byte
                Dim UIntA As UInteger = 1
                Dim UIntB As UInteger = 0

                ' Each row starts with the filter type (0 = none)
                For IntRow As Integer = 0 To ObjImage.Height - 1
                    Buffer.BlockCopy(ObjImage.Pixels, IntRow * ObjImage.Width, ArrRows, IntRow * (ObjImage.Width + 1) + 1, ObjImage.Width)
                Next
                For Each BytValue As Byte In ArrRows
                    UIntA = (UIntA + BytValue) Mod 65521UI
                    UIntB = (UIntB + UIntA) Mod 65521UI
                Next

                Using ObjDeflate As New DeflateStream(ObjData, CompressionMode.Compress, True)
                    ObjDeflate.Write(ArrRows, 0, ArrRows.Length)
                End Using

                WriteUInt32(ObjData, (UIntB << 16) Or UIntA)
                WriteChunk(ObjOutput, "IDAT", ObjData.ToArray())

            End Using

            WriteChunk(ObjOutput, "IEND", New Byte() {})
            MdlFormat.WriteFile(StrFileName, ObjOutput.ToArray())

        End Using

    End Sub

    Private Function ReadUInt32(ArrBytes As Byte(), IntPosition As Integer) As Integer
        Return (CInt(ArrBytes(IntPosition) And &H7F) << 24) Or (CInt(ArrBytes(IntPosition + 1)) << 16) Or (CInt(ArrBytes(IntPosition + 2)) << 8) Or ArrBytes(IntPosition + 3)
    End Function

    ''' <summary>
    ''' Reads an indexed PNG file with 8 bits per pixel.
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    ''' <returns>The image, or Nothing if the PNG file is of another type</returns>
    Public Function ReadIndexed(StrFileName As String) As ClsIndexedImage

        ' The type is in the first 33 bytes, so there is no need to read each full color image completely
        Dim ArrHeader(32) As Byte
        Using ObjStream As New FileStream(StrFileName, FileMode.Open, FileAccess.Read, FileShare.Read)
            If ObjStream.Read(ArrHeader, 0, 33) < 33 Then
                Return Nothing
            End If
        End Using
        For IntIndex As Integer = 0 To 7
            If ArrHeader(IntIndex) <> ArrSignature(IntIndex) Then
                Return Nothing
            End If
        Next

        ' 8 bits, indexed, not interlaced
        If ArrHeader(24) <> 8 Or ArrHeader(25) <> 3 Or ArrHeader(28) <> 0 Then
            Return Nothing
        End If

        Dim ArrBytes As Byte() = File.ReadAllBytes(StrFileName)
        Dim ObjImage As New ClsIndexedImage With {.Width = ReadUInt32(ArrBytes, 16), .Height = ReadUInt32(ArrBytes, 20)}
        Dim IntPosition As Integer = 8

        Using ObjData As New MemoryStream()

            While IntPosition + 12 <= ArrBytes.Length

                Dim IntLength As Integer = ReadUInt32(ArrBytes, IntPosition)
                Dim StrType As String = Encoding.ASCII.GetString(ArrBytes, IntPosition + 4, 4)
                Dim IntContents As Integer = IntPosition + 8

                If IntLength > ArrBytes.Length - IntContents - 4 Then
                    Throw New InvalidDataException("The PNG file ends in the middle of a block (" & StrType & ").")
                End If

                Select Case StrType

                    Case "PLTE"
                        ReDim ObjImage.Colors(IntLength \ 3 - 1)
                        For IntIndex As Integer = 0 To ObjImage.Colors.Length - 1
                            ObjImage.Colors(IntIndex) = Color.FromArgb(255, ArrBytes(IntContents + IntIndex * 3), ArrBytes(IntContents + IntIndex * 3 + 1), ArrBytes(IntContents + IntIndex * 3 + 2)).ToArgb()
                        Next

                    Case "tRNS"
                        For IntIndex As Integer = 0 To Math.Min(IntLength, ObjImage.Colors.Length) - 1
                            ObjImage.Colors(IntIndex) = Color.FromArgb(ArrBytes(IntContents + IntIndex), Color.FromArgb(ObjImage.Colors(IntIndex))).ToArgb()
                        Next

                    Case "IDAT"
                        ObjData.Write(ArrBytes, IntContents, IntLength)

                    Case "IEND"
                        Exit While

                End Select

                IntPosition = IntContents + IntLength + 4

            End While

            If IsNothing(ObjImage.Colors) = True Then
                Throw New InvalidDataException("The PNG file has no color palette.")
            End If

            ' Skip the 2 zlib bytes
            ObjData.Position = 2
            ReDim ObjImage.Pixels(ObjImage.Width * ObjImage.Height - 1)

            Dim ArrPrevious(ObjImage.Width - 1) As Byte
            Dim ArrRow(ObjImage.Width) As Byte

            Using ObjInflate As New DeflateStream(ObjData, CompressionMode.Decompress)

                For IntRow As Integer = 0 To ObjImage.Height - 1

                    Dim IntRead As Integer = 0
                    While IntRead < ArrRow.Length
                        Dim IntBytes As Integer = ObjInflate.Read(ArrRow, IntRead, ArrRow.Length - IntRead)
                        If IntBytes = 0 Then
                            Throw New InvalidDataException("The PNG file ends in row " & (IntRow + 1) & " of " & ObjImage.Height & ".")
                        End If
                        IntRead += IntBytes
                    End While

                    ' Other programs may store the difference with the pixel on the left (A), above (B) or above on the left (C)
                    For IntX As Integer = 0 To ObjImage.Width - 1

                        Dim IntA As Integer = If(IntX = 0, 0, ObjImage.Pixels(IntRow * ObjImage.Width + Math.Max(0, IntX - 1)))
                        Dim IntB As Integer = ArrPrevious(IntX)
                        Dim IntC As Integer = If(IntX = 0, 0, ArrPrevious(Math.Max(0, IntX - 1)))
                        Dim IntPredicted As Integer = 0

                        Select Case ArrRow(0)
                            Case 1 : IntPredicted = IntA
                            Case 2 : IntPredicted = IntB
                            Case 3 : IntPredicted = (IntA + IntB) \ 2
                            Case 4
                                Dim IntDistanceA As Integer = Math.Abs(IntB - IntC)
                                Dim IntDistanceB As Integer = Math.Abs(IntA - IntC)
                                Dim IntDistanceC As Integer = Math.Abs(IntA + IntB - 2 * IntC)
                                IntPredicted = If(IntDistanceA <= IntDistanceB And IntDistanceA <= IntDistanceC, IntA, If(IntDistanceB <= IntDistanceC, IntB, IntC))
                        End Select

                        ObjImage.Pixels(IntRow * ObjImage.Width + IntX) = CByte((ArrRow(IntX + 1) + IntPredicted) And &HFF)

                    Next

                    Buffer.BlockCopy(ObjImage.Pixels, IntRow * ObjImage.Width, ArrPrevious, 0, ObjImage.Width)

                Next

            End Using

        End Using

        For Each BytIndex As Byte In ObjImage.Pixels
            If BytIndex >= ObjImage.Colors.Length Then
                Throw New InvalidDataException("The PNG file uses color " & BytIndex & ", but its palette has only " & ObjImage.Colors.Length & " colors.")
            End If
        Next

        Return ObjImage

    End Function

End Module

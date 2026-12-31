Option Explicit On

Imports System.IO
Imports System.Text

''' <summary>
''' Describes where everything is located in the bytes of a ZT1 Graphic file.
''' </summary>
Public Class ClsGraphicLayout

    Public HasFATZBytes As Boolean = False ' File starts with the (reversed) "ZTAF" bytes
    Public HasBackgroundFrame As Byte = 0
    Public AnimationSpeed As Integer = 0
    Public PaletteName As String = "" ' As written in the file, relative to the root folder
    Public FrameCount As Integer = 0 ' As written in the file: does not include the background frame
    Public FramePositions As New Generic.List(Of Integer) ' Position of the first byte of each frame (after the 4 bytes which contain the length)
    Public FrameLengths As New Generic.List(Of Integer)
    Public Warnings As New Generic.List(Of String) ' Things which are not right, but do not prevent reading the graphic

End Class

''' <summary>
''' Contains everything about the byte layout of ZT1 Graphics. No user interface and no settings.
''' </summary>
Module MdlFormat

    ''' <summary>
    ''' Number of bytes before the drawing instructions of a frame: height, width, offset Y, offset X, 2 unknown bytes.
    ''' </summary>
    Public Const IntFrameHeaderLength As Integer = 10

    ''' <summary>
    ''' Extension of files which are still being written
    ''' </summary>
    Public Const StrTemporaryExtension As String = ".zttmp"

    ''' <summary>
    ''' The highest bit of the height indicates the compressed shadow format, introduced in Marine Mania.
    ''' </summary>
    Private Const IntShadowFlag As Integer = &H8000

    ''' <summary>
    ''' Pixel limit of one frame. Prevents a damaged file from allocating gigabytes of memory.
    ''' </summary>
    Private Const IntMaxPixels As Integer = 64 * 1024 * 1024

    Public Function ReadUInt16(ArrBytes As Byte(), IntPosition As Integer) As Integer
        Return CInt(ArrBytes(IntPosition)) Or (CInt(ArrBytes(IntPosition + 1)) << 8)
    End Function

    ''' <summary>
    ''' Offsets are signed: 0000 to 7FFF is positive, 8000 to FFFF is negative.
    ''' </summary>
    Public Function ReadInt16(ArrBytes As Byte(), IntPosition As Integer) As Integer
        Dim IntValue As Integer = ReadUInt16(ArrBytes, IntPosition)
        Return If(IntValue > Short.MaxValue, IntValue - 65536, IntValue)
    End Function

    Public Function ReadInt32(ArrBytes As Byte(), IntPosition As Integer) As Integer
        Return ReadUInt16(ArrBytes, IntPosition) Or (ReadUInt16(ArrBytes, IntPosition + 2) << 16)
    End Function

    Public Sub WriteInt16(ArrBytes As Byte(), IntPosition As Integer, IntValue As Integer)
        ArrBytes(IntPosition) = CByte(IntValue And &HFF)
        ArrBytes(IntPosition + 1) = CByte((IntValue >> 8) And &HFF)
    End Sub

    Public Sub AddInt32(LstBytes As Generic.List(Of Byte), IntValue As Integer)
        LstBytes.Add(CByte(IntValue And &HFF))
        LstBytes.Add(CByte((IntValue >> 8) And &HFF))
        LstBytes.Add(CByte((IntValue >> 16) And &HFF))
        LstBytes.Add(CByte((IntValue >> 24) And &HFF))
    End Sub

    Public Function IsValidOffset(IntOffset As Integer) As Boolean
        Return IntOffset >= Short.MinValue And IntOffset <= Short.MaxValue
    End Function

    ''' <summary>
    ''' Finds the header values and the position of each frame.
    ''' </summary>
    ''' <param name="ArrBytes">Contents of a ZT1 Graphic file</param>
    ''' <param name="BlnHeaderOnly">Stop after the number of frames. The bytes may be incomplete after that.</param>
    ''' <exception cref="InvalidDataException">The bytes are not a (complete) ZT1 Graphic. The message mentions the position.</exception>
    Public Function ParseGraphic(ArrBytes As Byte(), Optional BlnHeaderOnly As Boolean = False) As ClsGraphicLayout

        Dim ObjLayout As New ClsGraphicLayout
        Dim IntPosition As Integer = 0

        ' 46 41 54 5A 00 00 00 00 (00 or 01) = FATZ. 01 = the last frame is a background frame.
        If ArrBytes.Length >= 9 AndAlso ArrBytes(0) = &H46 AndAlso ArrBytes(1) = &H41 AndAlso ArrBytes(2) = &H54 AndAlso ArrBytes(3) = &H5A Then
            ObjLayout.HasFATZBytes = True
            ObjLayout.HasBackgroundFrame = If(ArrBytes(8) = 1, CByte(1), CByte(0))
            If ArrBytes(8) > 1 Then
                ObjLayout.Warnings.Add("Byte 8 should be 0 or 1 (background frame), but it is " & ArrBytes(8) & ".")
            End If
            IntPosition = 9
        End If

        If ArrBytes.Length < IntPosition + 8 Then
            Throw New InvalidDataException("The file only has " & ArrBytes.Length & " bytes. This is too short for a ZT1 Graphic.")
        End If

        ObjLayout.AnimationSpeed = ReadInt32(ArrBytes, IntPosition)

        ' The length includes the NUL character at the end
        Dim IntNameLength As Integer = ReadInt32(ArrBytes, IntPosition + 4)
        IntPosition += 8

        If IntNameLength < 1 Or IntNameLength > ArrBytes.Length - IntPosition - 4 Then
            Throw New InvalidDataException("The length of the color palette name at byte " & (IntPosition - 4) & " is " & IntNameLength & ". This is not possible for this file.")
        End If

        ObjLayout.PaletteName = Encoding.Default.GetString(ArrBytes, IntPosition, IntNameLength - 1)
        IntPosition += IntNameLength

        ObjLayout.FrameCount = ReadInt32(ArrBytes, IntPosition)
        IntPosition += 4

        If BlnHeaderOnly = True Then
            Return ObjLayout
        End If

        If ObjLayout.FrameCount < 0 Then
            Throw New InvalidDataException("The number of frames at byte " & (IntPosition - 4) & " is " & ObjLayout.FrameCount & ".")
        End If

        Dim LngFramesExpected As Long = CLng(ObjLayout.FrameCount) + ObjLayout.HasBackgroundFrame

        While ObjLayout.FramePositions.Count < LngFramesExpected AndAlso IntPosition < ArrBytes.Length

            If IntPosition + 4 > ArrBytes.Length Then
                Throw New InvalidDataException("The file ends at byte " & ArrBytes.Length & ", in the length of frame " & (ObjLayout.FramePositions.Count + 1) & ".")
            End If

            Dim IntLength As Integer = ReadInt32(ArrBytes, IntPosition)
            IntPosition += 4

            If IntLength < 0 Or IntLength > ArrBytes.Length - IntPosition Then
                Throw New InvalidDataException("Frame " & (ObjLayout.FramePositions.Count + 1) & " at byte " & (IntPosition - 4) & " should have " & IntLength & " bytes, but only " & (ArrBytes.Length - IntPosition) & " bytes are left.")
            End If

            ObjLayout.FramePositions.Add(IntPosition)
            ObjLayout.FrameLengths.Add(IntLength)
            IntPosition += IntLength

        End While

        If ObjLayout.FramePositions.Count < LngFramesExpected Then
            ObjLayout.Warnings.Add("The file should have " & LngFramesExpected & " frames, but it only has " & ObjLayout.FramePositions.Count & ".")
        End If
        If IntPosition < ArrBytes.Length Then
            ObjLayout.Warnings.Add((ArrBytes.Length - IntPosition) & " extra bytes after the last frame.")
        End If

        Return ObjLayout

    End Function

    ''' <summary>
    ''' Checks if a file is a ZT1 Graphic, based on the first bytes. Having no file extension is not enough: a readme file could have none either.
    ''' </summary>
    ''' <param name="StrFileName">Source file name</param>
    Public Function IsGraphicFile(StrFileName As String) As Boolean

        If Path.GetExtension(StrFileName) <> "" Then
            Return False
        End If

        Dim ArrBytes(1023) As Byte
        Dim IntBytes As Integer

        Using ObjStream As New FileStream(StrFileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            IntBytes = ObjStream.Read(ArrBytes, 0, ArrBytes.Length)
        End Using

        Array.Resize(ArrBytes, IntBytes)

        Try
            Return ParseGraphic(ArrBytes, True).PaletteName.EndsWith(".pal", StringComparison.OrdinalIgnoreCase)
        Catch ex As InvalidDataException
            Return False
        End Try

    End Function

    ''' <summary>
    ''' Whether these frame bytes use the compressed shadow format (black pixels only, no color indexes).
    ''' </summary>
    Public Function IsShadowFrame(ArrBytes As Byte()) As Boolean
        Return ArrBytes.Length >= 2 AndAlso (ReadUInt16(ArrBytes, 0) And IntShadowFlag) <> 0
    End Function

    ''' <summary>
    ''' Size of a frame, without decoding it.
    ''' </summary>
    Public Function GetFrameSize(ArrBytes As Byte()) As Size
        If ArrBytes.Length < IntFrameHeaderLength Then
            Return Size.Empty
        End If
        Return New Size(ReadUInt16(ArrBytes, 2), ReadUInt16(ArrBytes, 0) And Not IntShadowFlag)
    End Function

    ''' <summary>
    ''' Converts the bytes of a frame to one color index per pixel, from left to right and from top to bottom. 0 = transparent.
    ''' In the shadow format, index 1 is used for each (black) pixel.
    ''' </summary>
    ''' <param name="ArrBytes">Bytes of one frame</param>
    ''' <param name="LstWarnings">Receives things which are not right, but do not prevent showing the frame. May be Nothing.</param>
    ''' <exception cref="InvalidDataException">The frame is damaged. The message mentions the row and the position.</exception>
    Public Function DecodeFrame(ArrBytes As Byte(), Optional LstWarnings As Generic.List(Of String) = Nothing) As Byte()

        If ArrBytes.Length < IntFrameHeaderLength Then
            Throw New InvalidDataException("The frame only has " & ArrBytes.Length & " bytes, while at least " & IntFrameHeaderLength & " are needed.")
        End If

        Dim ObjSize As Size = GetFrameSize(ArrBytes)
        Dim BlnShadow As Boolean = IsShadowFrame(ArrBytes)

        If CLng(ObjSize.Width) * ObjSize.Height > IntMaxPixels Then
            Throw New InvalidDataException("The frame has impossible dimensions: " & ObjSize.Width & " x " & ObjSize.Height & " pixels.")
        End If

        Dim ArrPixels(ObjSize.Width * ObjSize.Height - 1) As Byte
        Dim IntPosition As Integer = IntFrameHeaderLength
        Dim IntRow As Integer = 0
        Dim IntRowsTooWide As Integer = 0

        While IntRow < ObjSize.Height AndAlso IntPosition < ArrBytes.Length

            ' Each row: [number of blocks], followed by the blocks: [pixels to skip][pixels to draw][color indexes, not for shadows]
            Dim IntBlocks As Integer = ArrBytes(IntPosition)
            Dim IntX As Integer = 0
            Dim BlnTooWide As Boolean = False
            IntPosition += 1

            For IntBlock As Integer = 1 To IntBlocks

                If IntPosition + 2 > ArrBytes.Length Then
                    Throw New InvalidDataException("Row " & (IntRow + 1) & " of " & ObjSize.Height & " is incomplete: the frame ends at byte " & ArrBytes.Length & ".")
                End If

                Dim IntPixels As Integer = ArrBytes(IntPosition + 1)
                IntX += ArrBytes(IntPosition)
                IntPosition += 2

                If BlnShadow = False AndAlso IntPosition + IntPixels > ArrBytes.Length Then
                    Throw New InvalidDataException("Row " & (IntRow + 1) & " of " & ObjSize.Height & " is incomplete: " & IntPixels & " pixels expected at byte " & IntPosition & ", but the frame ends at byte " & ArrBytes.Length & ".")
                End If

                ' Pixels outside of the image are not drawn
                Dim IntVisible As Integer = Math.Max(0, Math.Min(IntPixels, ObjSize.Width - IntX))
                If IntVisible < IntPixels Then
                    BlnTooWide = True
                End If

                If BlnShadow = True Then
                    Dim IntStart As Integer = IntRow * ObjSize.Width + IntX
                    For IntPixel As Integer = IntStart To IntStart + IntVisible - 1
                        ArrPixels(IntPixel) = 1
                    Next
                Else
                    If IntVisible > 0 Then
                        Buffer.BlockCopy(ArrBytes, IntPosition, ArrPixels, IntRow * ObjSize.Width + IntX, IntVisible)
                    End If
                    IntPosition += IntPixels
                End If

                IntX += IntPixels

            Next

            If BlnTooWide = True Then
                IntRowsTooWide += 1
            End If
            IntRow += 1

        End While

        If IsNothing(LstWarnings) = False Then
            If IntRowsTooWide > 0 Then
                LstWarnings.Add(IntRowsTooWide & " row(s) have more pixels than the width of " & ObjSize.Width & ".")
            End If
            If IntRow < ObjSize.Height And ObjSize.Width > 0 Then
                LstWarnings.Add("Only " & IntRow & " of " & ObjSize.Height & " rows are present.")
            End If
            If IntPosition < ArrBytes.Length Then
                ' Graphics created with APE often have this
                LstWarnings.Add((ArrBytes.Length - IntPosition) & " unused bytes at the end of the frame.")
            End If
        End If

        Return ArrPixels

    End Function

    ''' <summary>
    ''' Converts color indexes to the bytes of a frame. This is the opposite of DecodeFrame().
    ''' </summary>
    ''' <param name="ArrPixels">One color index per pixel, 0 = transparent</param>
    ''' <param name="IntWidth">Width in pixels</param>
    ''' <param name="IntHeight">Height in pixels</param>
    ''' <param name="IntOffsetX">Offset X</param>
    ''' <param name="IntOffsetY">Offset Y</param>
    ''' <param name="ArrUnknownBytes">The 2 bytes with an unknown purpose</param>
    ''' <param name="BlnShadow">Write the compressed shadow format</param>
    Public Function EncodeFrame(ArrPixels As Byte(), IntWidth As Integer, IntHeight As Integer, IntOffsetX As Integer, IntOffsetY As Integer, ArrUnknownBytes As Byte(), Optional BlnShadow As Boolean = False) As Byte()

        If IntWidth > UShort.MaxValue Or IntHeight >= IntShadowFlag Then
            Throw New InvalidDataException("An image of " & IntWidth & " x " & IntHeight & " pixels is too large for a ZT1 Graphic.")
        End If
        If IsValidOffset(IntOffsetX) = False Or IsValidOffset(IntOffsetY) = False Then
            Throw New InvalidDataException("The offsets " & IntOffsetX & ", " & IntOffsetY & " are not between " & Short.MinValue & " and " & Short.MaxValue & ".")
        End If

        Dim LstBytes As New Generic.List(Of Byte)(IntFrameHeaderLength + ArrPixels.Length)
        Dim ArrHeader(IntFrameHeaderLength - 1) As Byte

        WriteInt16(ArrHeader, 0, IntHeight Or If(BlnShadow, IntShadowFlag, 0))
        WriteInt16(ArrHeader, 2, IntWidth)
        WriteInt16(ArrHeader, 4, IntOffsetY)
        WriteInt16(ArrHeader, 6, IntOffsetX)
        ArrHeader(8) = ArrUnknownBytes(0)
        ArrHeader(9) = ArrUnknownBytes(1)
        LstBytes.AddRange(ArrHeader)

        For IntRow As Integer = 0 To IntHeight - 1

            Dim IntX As Integer = IntRow * IntWidth
            Dim IntEnd As Integer = IntX + IntWidth
            Dim IntCountPosition As Integer = LstBytes.Count
            Dim IntBlocks As Integer = 0

            ' The number of blocks is filled in at the end of the row
            LstBytes.Add(0)

            While IntX < IntEnd

                ' Both numbers are limited to 1 byte. If there is more, it continues in the next block.
                Dim IntSkip As Integer = 0
                While IntX < IntEnd AndAlso IntSkip < 255 AndAlso ArrPixels(IntX) = 0
                    IntSkip += 1
                    IntX += 1
                End While

                Dim IntStart As Integer = IntX
                If IntSkip < 255 Then
                    While IntX < IntEnd AndAlso IntX - IntStart < 255 AndAlso ArrPixels(IntX) <> 0
                        IntX += 1
                    End While
                End If

                LstBytes.Add(CByte(IntSkip))
                LstBytes.Add(CByte(IntX - IntStart))

                If BlnShadow = False Then
                    For IntPixel As Integer = IntStart To IntX - 1
                        LstBytes.Add(ArrPixels(IntPixel))
                    Next
                End If

                IntBlocks += 1

            End While

            If IntBlocks > 255 Then
                Throw New InvalidDataException("Row " & (IntRow + 1) & " has " & IntBlocks & " separate groups of pixels, while the limit is 255.")
            End If

            LstBytes(IntCountPosition) = CByte(IntBlocks)

        Next

        Return LstBytes.ToArray()

    End Function

    ''' <summary>
    ''' Replaces color indexes in the bytes of a frame, without changing anything else.
    ''' </summary>
    ''' <param name="ArrBytes">Bytes of one frame. These are changed.</param>
    ''' <param name="ArrNewIndexes">The new index for each of the 256 existing indexes</param>
    Public Sub RemapFrame(ArrBytes As Byte(), ArrNewIndexes As Byte())

        ' The shadow format has no color indexes
        If ArrBytes.Length <= IntFrameHeaderLength OrElse IsShadowFrame(ArrBytes) = True Then
            Exit Sub
        End If

        Dim IntPosition As Integer = IntFrameHeaderLength
        Dim IntRow As Integer = 0
        Dim IntHeight As Integer = GetFrameSize(ArrBytes).Height

        While IntRow < IntHeight AndAlso IntPosition < ArrBytes.Length

            Dim IntBlocks As Integer = ArrBytes(IntPosition)
            IntPosition += 1

            For IntBlock As Integer = 1 To IntBlocks
                Dim IntPixels As Integer = ArrBytes(IntPosition + 1)
                IntPosition += 2
                For IntPixel As Integer = IntPosition To IntPosition + IntPixels - 1
                    ArrBytes(IntPixel) = ArrNewIndexes(ArrBytes(IntPixel))
                Next
                IntPosition += IntPixels
            Next

            IntRow += 1

        End While

    End Sub

    ''' <summary>
    ''' Writes a file in such a way that the existing file is only replaced once all data has been written.
    ''' </summary>
    ''' <param name="StrFileName">Destination file name</param>
    ''' <param name="ArrBytes">Contents</param>
    Public Sub WriteFile(StrFileName As String, ArrBytes As Byte())

        Dim StrTemporaryFileName As String = StrFileName & StrTemporaryExtension

        Try

            File.WriteAllBytes(StrTemporaryFileName, ArrBytes)

            If File.Exists(StrFileName) = False Then
                File.Move(StrTemporaryFileName, StrFileName)
            Else
                Try
                    File.Replace(StrTemporaryFileName, StrFileName, Nothing)
                Catch ex As Exception When TypeOf ex Is IOException Or TypeOf ex Is PlatformNotSupportedException
                    ' Not every (network) drive supports this
                    File.Copy(StrTemporaryFileName, StrFileName, True)
                End Try
            End If

        Finally
            File.Delete(StrTemporaryFileName)
        End Try

    End Sub

End Module

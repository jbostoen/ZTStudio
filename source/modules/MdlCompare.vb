Imports System.Text

''' <summary>
''' Result of comparing two graphics
''' </summary>
Public Class ClsComparison

    Public Properties As New Generic.List(Of String) ' Differences in general properties
    Public Frames As New Generic.List(Of ClsFrameComparison)

    ''' <summary>
    ''' Whether both graphics look the same and have the same properties
    ''' </summary>
    Public ReadOnly Property IsEqual As Boolean
        Get
            Return Me.Properties.Count = 0 And Me.Frames.TrueForAll(Function(f) f.DifferentPixels = 0)
        End Get
    End Property

    ''' <summary>
    ''' Text for users
    ''' </summary>
    Public Function GetSummary() As String

        Dim SbText As New StringBuilder()
        SbText.AppendLine(If(Me.IsEqual, "Both graphics look the same.", "The graphics are different."))

        For Each StrProperty As String In Me.Properties
            SbText.AppendLine("- " & StrProperty)
        Next
        For Each ObjFrame As ClsFrameComparison In Me.Frames
            If ObjFrame.DifferentPixels > 0 Then
                SbText.AppendLine("- Frame " & ObjFrame.Number & ": " & ObjFrame.Details)
            End If
        Next

        Return SbText.ToString()

    End Function

End Class

''' <summary>
''' Result of comparing two frames
''' </summary>
Public Class ClsFrameComparison

    Public Number As Integer
    Public DifferentPixels As Integer
    Public Details As String

End Class

''' <summary>
''' Compares graphics
''' </summary>
Module MdlCompare

    ''' <summary>
    ''' Compares two graphics. What matters is what is visible: the same image can be stored in different ways.
    ''' </summary>
    ''' <param name="ObjFirst">First graphic</param>
    ''' <param name="ObjSecond">Second graphic</param>
    Public Function Compare(ObjFirst As ClsGraphic, ObjSecond As ClsGraphic) As ClsComparison

        Dim ObjResult As New ClsComparison

        AddDifference(ObjResult, "Animation speed", ObjFirst.AnimationSpeed, ObjSecond.AnimationSpeed)
        AddDifference(ObjResult, "Frames", ObjFirst.Frames.Count - ObjFirst.HasBackgroundFrame, ObjSecond.Frames.Count - ObjSecond.HasBackgroundFrame)
        AddDifference(ObjResult, "Background frame", If(ObjFirst.HasBackgroundFrame = 1, "yes", "no"), If(ObjSecond.HasBackgroundFrame = 1, "yes", "no"))

        For IntFrame As Integer = 0 To Math.Min(ObjFirst.Frames.Count - ObjFirst.HasBackgroundFrame, ObjSecond.Frames.Count - ObjSecond.HasBackgroundFrame) - 1

            Dim ObjFirstFrame As ClsFrame = ObjFirst.Frames(IntFrame)
            Dim ObjSecondFrame As ClsFrame = ObjSecond.Frames(IntFrame)

            Using BmFirst As ClsDirectBitmap = Render(ObjFirst, IntFrame), BmSecond As ClsDirectBitmap = Render(ObjSecond, IntFrame), BmDifferences As ClsDirectBitmap = GetDifferences(BmFirst, BmSecond)

                Dim IntDifferent As Integer = BmDifferences.Bits.Count(Function(i) i <> 0)
                Dim StrDetails As String = IntDifferent & " different pixels"

                If ObjFirstFrame.OffsetX <> ObjSecondFrame.OffsetX Or ObjFirstFrame.OffsetY <> ObjSecondFrame.OffsetY Then
                    StrDetails &= ", offsets (" & ObjFirstFrame.OffsetX & ", " & ObjFirstFrame.OffsetY & ") and (" & ObjSecondFrame.OffsetX & ", " & ObjSecondFrame.OffsetY & ")"
                End If

                Dim BmFirstCore As ClsDirectBitmap = ObjFirstFrame.GetCoreImageBitmap()
                Dim BmSecondCore As ClsDirectBitmap = ObjSecondFrame.GetCoreImageBitmap()

                If IsNothing(BmFirstCore) = False AndAlso IsNothing(BmSecondCore) = False AndAlso (BmFirstCore.Width <> BmSecondCore.Width Or BmFirstCore.Height <> BmSecondCore.Height) Then
                    StrDetails &= ", size " & BmFirstCore.Width & " x " & BmFirstCore.Height & " and " & BmSecondCore.Width & " x " & BmSecondCore.Height
                End If

                ObjResult.Frames.Add(New ClsFrameComparison With {.Number = IntFrame + 1, .DifferentPixels = IntDifferent, .Details = StrDetails})

            End Using

        Next

        Return ObjResult

    End Function

    Private Sub AddDifference(ObjResult As ClsComparison, StrName As String, StrFirst As String, StrSecond As String)
        If StrFirst <> StrSecond Then
            ObjResult.Properties.Add(StrName & ": " & StrFirst & " and " & StrSecond)
        End If
    End Sub

    ''' <summary>
    ''' Renders a frame as it is visible in the game, including the background frame. Settings of the main window have no influence.
    ''' </summary>
    ''' <param name="ObjGraphic">Graphic</param>
    ''' <param name="IntFrame">Index of the frame</param>
    ''' <param name="LstColors">Colors to use instead of the color palette of the graphic. Optional.</param>
    ''' <returns>ClsDirectBitmap. Offset (0, 0) is in the center.</returns>
    Public Function Render(ObjGraphic As ClsGraphic, IntFrame As Integer, Optional LstColors As Generic.List(Of Color) = Nothing) As ClsDirectBitmap

        Dim LstLayers As New Generic.List(Of ClsFrame)
        If ObjGraphic.HasBackgroundFrame = 1 Then
            LstLayers.Add(ObjGraphic.Frames(ObjGraphic.Frames.Count - 1))
        End If
        If IntFrame < ObjGraphic.Frames.Count - ObjGraphic.HasBackgroundFrame Then
            LstLayers.Add(ObjGraphic.Frames(IntFrame))
        End If
        LstLayers.RemoveAll(Function(f) IsNothing(f.GetCoreImageBitmap()))

        Dim IntHalfWidth As Integer = 1
        Dim IntHalfHeight As Integer = 1

        For Each ObjLayer As ClsFrame In LstLayers
            IntHalfWidth = Math.Max(IntHalfWidth, Math.Max(ObjLayer.OffsetX, ObjLayer.CoreImageBitmap.Width - ObjLayer.OffsetX))
            IntHalfHeight = Math.Max(IntHalfHeight, Math.Max(ObjLayer.OffsetY, ObjLayer.CoreImageBitmap.Height - ObjLayer.OffsetY))
        Next

        Dim BmOutput As New ClsDirectBitmap(IntHalfWidth * 2, IntHalfHeight * 2)

        For Each ObjLayer As ClsFrame In LstLayers
            If IsNothing(LstColors) = True Then
                MdlBitMap.DrawOnto(BmOutput, ObjLayer.CoreImageBitmap, IntHalfWidth - ObjLayer.OffsetX, IntHalfHeight - ObjLayer.OffsetY)
            Else
                Using BmLayer As ClsDirectBitmap = ObjLayer.RenderWithColors(LstColors)
                    MdlBitMap.DrawOnto(BmOutput, BmLayer, IntHalfWidth - ObjLayer.OffsetX, IntHalfHeight - ObjLayer.OffsetY)
                End Using
            End If
        Next

        Return BmOutput

    End Function

    ''' <summary>
    ''' Marks the pixels which are different in red. Both images are aligned to their center.
    ''' </summary>
    Public Function GetDifferences(BmFirst As ClsDirectBitmap, BmSecond As ClsDirectBitmap) As ClsDirectBitmap

        Dim IntMark As Integer = Color.Red.ToArgb()
        Dim BmOutput As New ClsDirectBitmap(Math.Max(BmFirst.Width, BmSecond.Width), Math.Max(BmFirst.Height, BmSecond.Height))

        Using BmFirstLarge As New ClsDirectBitmap(BmOutput.Width, BmOutput.Height), BmSecondLarge As New ClsDirectBitmap(BmOutput.Width, BmOutput.Height)

            MdlBitMap.DrawOnto(BmFirstLarge, BmFirst, (BmOutput.Width - BmFirst.Width) \ 2, (BmOutput.Height - BmFirst.Height) \ 2)
            MdlBitMap.DrawOnto(BmSecondLarge, BmSecond, (BmOutput.Width - BmSecond.Width) \ 2, (BmOutput.Height - BmSecond.Height) \ 2)

            For IntPixel As Integer = 0 To BmOutput.Bits.Length - 1
                If BmFirstLarge.Bits(IntPixel) <> BmSecondLarge.Bits(IntPixel) Then
                    BmOutput.Bits(IntPixel) = IntMark
                End If
            Next

        End Using

        Return BmOutput

    End Function

End Module

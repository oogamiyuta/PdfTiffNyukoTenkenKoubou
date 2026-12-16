Imports System.IO

' 多ページTIFFの読み取り専用点検。自前パーサー(外部ライブラリなし)。
' IFDタグから寸法・解像度・色空間・圧縮等を読み、無圧縮ページは画素平均で白紙/黒ページも判定する。
Public Class TiffPageInfo
    Public Property Index As Integer
    Public Property WidthPx As Long
    Public Property HeightPx As Long
    Public Property DpiX As Double
    Public Property DpiY As Double
    Public Property Photometric As Integer = -1   ' 0/1=白黒系, 2=RGB, 3=パレット, 5=CMYK
    Public Property BitsPerSample As String = ""
    Public Property SamplesPerPixel As Integer
    Public Property Compression As Integer = 1
    Public Property HasIccProfile As Boolean
    Public Property ExtraSamples As Integer
    Public Property HasPhotoshopTag As Boolean
    Public Property MeanBrightness As Double = -1 ' 0=黒, 255=白, -1=判定不可

    Public ReadOnly Property WidthMm As Double
        Get
            Return If(DpiX > 0, WidthPx / DpiX * 25.4, 0)
        End Get
    End Property

    Public ReadOnly Property HeightMm As Double
        Get
            Return If(DpiY > 0, HeightPx / DpiY * 25.4, 0)
        End Get
    End Property

    Public ReadOnly Property ColorLabel As String
        Get
            Select Case Photometric
                Case 0, 1 : Return "グレースケール/白黒"
                Case 2 : Return "RGB"
                Case 3 : Return "パレットカラー"
                Case 4 : Return "マスク"
                Case 5 : Return "CMYK"
                Case 6 : Return "YCbCr"
                Case 8 : Return "Lab"
                Case Else : Return $"不明({Photometric})"
            End Select
        End Get
    End Property

    Public ReadOnly Property CompressionLabel As String
        Get
            Select Case Compression
                Case 1 : Return "無圧縮"
                Case 5 : Return "LZW"
                Case 6, 7 : Return "JPEG"
                Case 32773 : Return "PackBits"
                Case 32946, 8 : Return "Deflate/ZIP"
                Case Else : Return $"圧縮コード{Compression}"
            End Select
        End Get
    End Property
End Class

Public Module TiffInspector

    Public Function Inspect(path As String, preset As NyukoPreset) As InspectionReport
        Dim report As New InspectionReport With {
            .FileName = IO.Path.GetFileName(path), .Kind = "TIFF"}
        Dim pages As List(Of TiffPageInfo)
        Try
            pages = ReadPages(path)
        Catch ex As Exception
            report.Add(0, "読み取り", CheckStatus.Ng,
                       $"TIFFを読み取れませんでした: {ex.Message}",
                       "ファイルが破損していないか確認してください。")
            Return report
        End Try
        report.PageCount = pages.Count
        If pages.Count = 0 Then
            report.Add(0, "読み取り", CheckStatus.Ng, "ページ(IFD)が見つかりません。",
                       "TIFFとして書き出し直してください。")
            Return report
        End If
        report.Add(0, "暗号化", CheckStatus.Ok, "TIFFに暗号化はありません。")

        ' ページサイズ混在(ピクセル寸法で比較)
        If pages.Count > 1 Then
            Dim first = pages(0)
            Dim mixed = pages.Skip(1).Any(Function(pg) pg.WidthPx <> first.WidthPx OrElse pg.HeightPx <> first.HeightPx)
            If mixed Then
                Dim detail = String.Join("、", pages.Select(Function(pg) $"{pg.Index}p:{pg.WidthPx}x{pg.HeightPx}px"))
                report.Add(0, "ページサイズ", CheckStatus.Ng,
                           $"ページのピクセル寸法が混在しています({detail})。",
                           "全ページを同じ寸法・解像度で書き出し直してください。")
            Else
                report.Add(0, "ページサイズ", CheckStatus.Ok,
                           $"全{pages.Count}ページ同じ寸法({first.WidthPx}x{first.HeightPx}px)です。")
            End If
        End If

        For Each pg In pages
            InspectPage(pg, preset, report)
        Next
        Return report
    End Function

    Private Sub InspectPage(pg As TiffPageInfo, preset As NyukoPreset, report As InspectionReport)
        Dim p = pg.Index
        ' 解像度
        If pg.DpiX <= 0 OrElse pg.DpiY <= 0 Then
            report.Add(p, "解像度", CheckStatus.Warn,
                       $"解像度(dpi)情報がありません({pg.WidthPx}x{pg.HeightPx}px)。仕上がりサイズを特定できません。",
                       $"書き出し時に{preset.MinImageDpi:F0}dpi等の解像度情報を付けてください。")
        Else
            Dim dpi = Math.Min(pg.DpiX, pg.DpiY)
            Dim sizeText = $"{pg.WidthMm:F1}x{pg.HeightMm:F1}mm"
            If dpi < preset.MinImageDpi * 0.75 Then
                report.Add(p, "解像度", CheckStatus.Ng,
                           $"{dpi:F0}dpi({sizeText})で基準{preset.MinImageDpi:F0}dpiを大きく下回っています。",
                           "高解像度で書き出し直してください。拡大しても画質は戻りません。")
            ElseIf dpi < preset.MinImageDpi Then
                report.Add(p, "解像度", CheckStatus.Warn,
                           $"{dpi:F0}dpi({sizeText})で基準{preset.MinImageDpi:F0}dpi未満です。",
                           "入稿先の指定解像度を確認してください。")
            Else
                report.Add(p, "解像度", CheckStatus.Ok,
                           $"{dpi:F0}dpi({sizeText})で基準を満たしています。")
            End If
        End If

        ' 色空間
        Select Case pg.Photometric
            Case 5
                report.Add(p, "色空間(RGB混入)", CheckStatus.Ok, "CMYKです。RGB混入はありません。")
            Case 2
                Dim status = If(preset.RequireCmyk, CheckStatus.Ng, CheckStatus.Warn)
                report.Add(p, "色空間(RGB混入)", status,
                           "RGBカラーです。印刷入稿では色が変わる原因になります。",
                           "CMYKに変換して書き出し直してください(入稿先がRGB入稿可の場合はそのままで構いません)。")
            Case 0, 1
                report.Add(p, "色空間(RGB混入)", CheckStatus.Warn,
                           "グレースケール/白黒です。カラー印刷のつもりなら確認してください。",
                           "カラーの場合はCMYKで書き出し直してください。")
            Case Else
                report.Add(p, "色空間(RGB混入)", CheckStatus.Warn,
                           $"{pg.ColorLabel}です。入稿先で扱えるか確認が必要です。",
                           "CMYKまたはグレースケールへの変換を検討してください。")
        End Select

        ' 白紙/黒ページ
        If pg.MeanBrightness < 0 Then
            report.Add(p, "白紙・黒ページ", CheckStatus.Warn,
                       $"{pg.CompressionLabel}のため画素から白紙/黒ページを判定できませんでした。",
                       "目視でも白紙・真っ黒なページがないか確認してください。")
        ElseIf pg.MeanBrightness > 252 Then
            report.Add(p, "白紙・黒ページ", CheckStatus.Warn,
                       $"ほぼ真っ白です(平均輝度{pg.MeanBrightness:F0}/255)。白紙ページの可能性があります。",
                       "意図した白紙でなければ書き出し漏れを確認してください。")
        ElseIf pg.MeanBrightness < 3 Then
            report.Add(p, "白紙・黒ページ", CheckStatus.Warn,
                       $"ほぼ真っ黒です(平均輝度{pg.MeanBrightness:F0}/255)。黒ページの可能性があります。",
                       "意図した黒ページでなければ書き出し設定を確認してください。")
        Else
            report.Add(p, "白紙・黒ページ", CheckStatus.Ok,
                       $"内容があります(平均輝度{pg.MeanBrightness:F0}/255)。")
        End If
    End Sub

    ' ---- TIFFパーサー ----
    Public Function ReadPages(path As String) As List(Of TiffPageInfo)
        Dim bytes = File.ReadAllBytes(path)
        If bytes.Length < 8 Then Throw New InvalidDataException("ファイルが小さすぎます")
        Dim littleEndian As Boolean
        If bytes(0) = &H49 AndAlso bytes(1) = &H49 Then
            littleEndian = True
        ElseIf bytes(0) = &H4D AndAlso bytes(1) = &H4D Then
            littleEndian = False
        Else
            Throw New InvalidDataException("TIFFヘッダー(II/MM)がありません")
        End If
        Dim magic = ReadU16(bytes, 2, littleEndian)
        If magic = 43 Then Throw New InvalidDataException("BigTIFFは未対応です")
        If magic <> 42 Then Throw New InvalidDataException("TIFFマジックナンバーが不正です")

        Dim pages As New List(Of TiffPageInfo)
        Dim ifdOffset = CLng(ReadU32(bytes, 4, littleEndian))
        Dim guard = 0
        While ifdOffset > 0 AndAlso ifdOffset + 2 <= bytes.Length AndAlso guard < 10000
            guard += 1
            Dim pg = ParseIfd(bytes, ifdOffset, littleEndian, pages.Count + 1)
            pages.Add(pg.Info)
            ifdOffset = pg.NextOffset
        End While
        Return pages
    End Function

    Private Function ParseIfd(bytes As Byte(), offset As Long, le As Boolean, index As Integer) As (Info As TiffPageInfo, NextOffset As Long)
        Dim info As New TiffPageInfo With {.Index = index}
        Dim entryCount = ReadU16(bytes, CInt(offset), le)
        Dim stripOffsets As New List(Of Long)
        Dim stripByteCounts As New List(Of Long)
        Dim resUnit = 2 ' 2=inch, 3=cm
        Dim xRes As Double = 0, yRes As Double = 0

        For i = 0 To entryCount - 1
            Dim e = CInt(offset) + 2 + i * 12
            If e + 12 > bytes.Length Then Exit For
            Dim tag = ReadU16(bytes, e, le)
            Dim type = ReadU16(bytes, e + 2, le)
            Dim count = ReadU32(bytes, e + 4, le)
            Dim values = ReadValues(bytes, e, type, count, le)
            Select Case tag
                Case 256 : info.WidthPx = FirstLong(values)
                Case 257 : info.HeightPx = FirstLong(values)
                Case 258 : info.BitsPerSample = String.Join("/", values.Select(Function(v) CInt(v).ToString()))
                Case 259 : info.Compression = CInt(FirstLong(values))
                Case 262 : info.Photometric = CInt(FirstLong(values))
                Case 273 : stripOffsets = values.Select(Function(v) CLng(v)).ToList()
                Case 277 : info.SamplesPerPixel = CInt(FirstLong(values))
                Case 279 : stripByteCounts = values.Select(Function(v) CLng(v)).ToList()
                Case 282 : xRes = FirstDouble(values)
                Case 283 : yRes = FirstDouble(values)
                Case 296 : resUnit = CInt(FirstLong(values))
                Case 338 : info.ExtraSamples = CInt(count)
                Case 34675 : info.HasIccProfile = True
                Case 37724 : info.HasPhotoshopTag = True
            End Select
        Next

        Dim factor = If(resUnit = 3, 2.54, 1.0) ' cm→inch
        info.DpiX = xRes * factor
        info.DpiY = yRes * factor
        If info.SamplesPerPixel <= 0 Then info.SamplesPerPixel = 1

        ' 無圧縮のみ画素平均を取る(サンプリング)
        If info.Compression = 1 AndAlso stripOffsets.Count > 0 Then
            info.MeanBrightness = SampleMean(bytes, stripOffsets, stripByteCounts, info)
        End If

        Dim nextPos = CInt(offset) + 2 + entryCount * 12
        Dim nextOffset As Long = 0
        If nextPos + 4 <= bytes.Length Then nextOffset = ReadU32(bytes, nextPos, le)
        Return (info, nextOffset)
    End Function

    Private Function SampleMean(bytes As Byte(), offsets As List(Of Long),
                                counts As List(Of Long), info As TiffPageInfo) As Double
        Dim spp = Math.Max(1, info.SamplesPerPixel)
        Dim sum As Double = 0
        Dim sampled As Long = 0
        For s = 0 To offsets.Count - 1
            Dim start = offsets(s)
            Dim length = If(s < counts.Count, counts(s), 0)
            If start < 0 OrElse start >= bytes.Length Then Continue For
            length = Math.Min(length, bytes.Length - start)
            Dim stepBytes = Math.Max(spp, CInt(Math.Max(1, length \ 20000)) * spp)
            Dim pos = start
            While pos + spp <= start + length
                Dim v As Double
                If info.Photometric = 5 AndAlso spp >= 4 Then
                    ' CMYK: Kが強いほど暗い。簡易輝度 = 255*(1-K/255)*(1-平均CMY/255)
                    Dim cmy = (CInt(bytes(CInt(pos))) + bytes(CInt(pos) + 1) + bytes(CInt(pos) + 2)) / 3.0
                    v = 255.0 * (1 - bytes(CInt(pos) + 3) / 255.0) * (1 - cmy / 255.0)
                ElseIf spp >= 3 Then
                    v = (CInt(bytes(CInt(pos))) + bytes(CInt(pos) + 1) + bytes(CInt(pos) + 2)) / 3.0
                Else
                    v = bytes(CInt(pos))
                    If info.Photometric = 0 Then v = 255 - v
                End If
                sum += v
                sampled += 1
                pos += stepBytes
            End While
        Next
        Return If(sampled > 0, sum / sampled, -1)
    End Function

    Private Function FirstLong(values As List(Of Double)) As Long
        Return If(values.Count > 0, CLng(values(0)), 0)
    End Function

    Private Function FirstDouble(values As List(Of Double)) As Double
        Return If(values.Count > 0, values(0), 0)
    End Function

    Private Function TypeSize(type As Integer) As Integer
        Select Case type
            Case 1, 2, 6, 7 : Return 1
            Case 3, 8 : Return 2
            Case 4, 9, 11 : Return 4
            Case 5, 10, 12 : Return 8
            Case Else : Return 1
        End Select
    End Function

    Private Function ReadValues(bytes As Byte(), entryPos As Integer, type As Integer,
                                count As UInteger, le As Boolean) As List(Of Double)
        Dim result As New List(Of Double)
        Dim totalBytes = CLng(count) * TypeSize(type)
        Dim dataPos As Long
        If totalBytes <= 4 Then
            dataPos = entryPos + 8
        Else
            dataPos = ReadU32(bytes, entryPos + 8, le)
        End If
        Dim limit = Math.Min(CLng(count), 100000L)
        For i = 0 To limit - 1
            Dim pos = dataPos + i * TypeSize(type)
            If pos < 0 OrElse pos + TypeSize(type) > bytes.Length Then Exit For
            Select Case type
                Case 1, 2, 6, 7
                    result.Add(bytes(CInt(pos)))
                Case 3, 8
                    result.Add(ReadU16(bytes, CInt(pos), le))
                Case 4, 9, 11
                    result.Add(ReadU32(bytes, CInt(pos), le))
                Case 5, 10
                    Dim num = ReadU32(bytes, CInt(pos), le)
                    Dim den = ReadU32(bytes, CInt(pos) + 4, le)
                    result.Add(If(den = 0, 0, num / den))
                Case Else
                    result.Add(0)
            End Select
        Next
        Return result
    End Function

    Private Function ReadU16(bytes As Byte(), pos As Integer, le As Boolean) As Integer
        If le Then Return bytes(pos) Or (CInt(bytes(pos + 1)) << 8)
        Return (CInt(bytes(pos)) << 8) Or bytes(pos + 1)
    End Function

    Private Function ReadU32(bytes As Byte(), pos As Integer, le As Boolean) As UInteger
        If le Then
            Return CUInt(bytes(pos)) Or (CUInt(bytes(pos + 1)) << 8) Or
                   (CUInt(bytes(pos + 2)) << 16) Or (CUInt(bytes(pos + 3)) << 24)
        End If
        Return (CUInt(bytes(pos)) << 24) Or (CUInt(bytes(pos + 1)) << 16) Or
               (CUInt(bytes(pos + 2)) << 8) Or CUInt(bytes(pos + 3))
    End Function
End Module

Imports System.IO
Imports System.Text

' selftest用のテストPDF/TIFF生成(外部素材なし、ダミーデータのみ)。
Public Module TestDataFactory

    ' ---- PDF生成 ----
    Private Function BuildPdf(objects As List(Of Byte()), rootNum As Integer,
                              Optional encryptNum As Integer = 0) As Byte()
        Using ms As New MemoryStream()
            Dim write = Sub(s As String)
                            Dim b = Encoding.ASCII.GetBytes(s)
                            ms.Write(b, 0, b.Length)
                        End Sub
            write("%PDF-1.4" & vbLf)
            Dim offsets As New List(Of Long)
            For i = 0 To objects.Count - 1
                offsets.Add(ms.Position)
                write($"{i + 1} 0 obj" & vbLf)
                ms.Write(objects(i), 0, objects(i).Length)
                write(vbLf & "endobj" & vbLf)
            Next
            Dim xrefPos = ms.Position
            write($"xref{vbLf}0 {objects.Count + 1}{vbLf}")
            write("0000000000 65535 f " & vbLf)
            For Each off In offsets
                write($"{off:D10} 00000 n {vbLf}")
            Next
            Dim trailer = $"<< /Size {objects.Count + 1} /Root {rootNum} 0 R"
            If encryptNum > 0 Then trailer &= $" /Encrypt {encryptNum} 0 R"
            trailer &= " >>"
            write($"trailer{vbLf}{trailer}{vbLf}startxref{vbLf}{xrefPos}{vbLf}%%EOF")
            Return ms.ToArray()
        End Using
    End Function

    Private Function Obj(s As String) As Byte()
        Return Encoding.ASCII.GetBytes(s)
    End Function

    Private Function StreamObj(dict As String, data As Byte()) As Byte()
        Dim head = Encoding.ASCII.GetBytes($"<< {dict} /Length {data.Length} >>" & vbLf & "stream" & vbLf)
        Dim tail = Encoding.ASCII.GetBytes(vbLf & "endstream")
        Return head.Concat(data).Concat(tail).ToArray()
    End Function

    Private Function ContentObj(content As String) As Byte()
        Return StreamObj("", Encoding.ASCII.GetBytes(content))
    End Function

    ' 良いPDF: 2ページ同サイズ、塗り足し3mm、CMYK画像360dpi相当、埋め込みフォントあり
    Public Function CreateGoodPdf(path As String) As String
        Dim imgData(1000 * 1000 * 4 - 1) As Byte
        For i = 0 To imgData.Length - 1 : imgData(i) = 40 : Next
        Dim objects As New List(Of Byte()) From {
            Obj("<< /Type /Catalog /Pages 2 0 R >>"),
            Obj("<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 532 745] /TrimBox [8.5 8.5 523.5 736.5] /BleedBox [0 0 532 745] /Contents 5 0 R /Resources << /Font << /F1 7 0 R /F2 8 0 R >> /XObject << /Im1 9 0 R >> >> >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 532 745] /TrimBox [8.5 8.5 523.5 736.5] /BleedBox [0 0 532 745] /Contents 6 0 R /Resources << /Font << /F1 7 0 R >> >> >>"),
            ContentObj("0 0.5 0.5 0 k 20 20 200 200 re f q 200 0 0 200 100 300 cm /Im1 Do Q BT /F1 24 Tf 60 650 Td (Sample Page 1) Tj ET"),
            ContentObj("BT /F1 24 Tf 60 650 Td (Sample Page 2) Tj ET"),
            Obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
            Obj("<< /Type /Font /Subtype /TrueType /BaseFont /ABCDEF+CustomFont /FirstChar 32 /LastChar 32 /Widths [500] /Encoding /WinAnsiEncoding /FontDescriptor 10 0 R >>"),
            StreamObj("/Type /XObject /Subtype /Image /Width 1000 /Height 1000 /ColorSpace /DeviceCMYK /BitsPerComponent 8", imgData),
            Obj("<< /Type /FontDescriptor /FontName /ABCDEF+CustomFont /Flags 4 /FontFile2 11 0 R >>"),
            StreamObj("/Length1 16", Encoding.ASCII.GetBytes("dummyfontdata123"))
        }
        File.WriteAllBytes(path, BuildPdf(objects, 1))
        Return path
    End Function

    ' 悪いPDF: サイズ混在、RGB低解像度画像、未埋め込みフォント、白紙、黒ベタ、塗り足しなし
    Public Function CreateBadPdf(path As String) As String
        Dim imgData(10 * 10 * 3 - 1) As Byte
        For i = 0 To imgData.Length - 1 : imgData(i) = 200 : Next
        Dim objects As New List(Of Byte()) From {
            Obj("<< /Type /Catalog /Pages 2 0 R >>"),
            Obj("<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 6 0 R /Resources << /Font << /F1 9 0 R /F2 10 0 R >> /XObject << /Im1 11 0 R >> >> >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 420 595] /Contents 7 0 R /Resources << /Font << /F1 9 0 R >> >> >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 8 0 R /Resources << >> >>"),
            ContentObj("1 0 0 rg 20 20 100 100 re f q 400 0 0 400 50 200 cm /Im1 Do Q BT /F1 24 Tf 60 750 Td (Bad Sample) Tj ET"),
            ContentObj("0 g 0 0 420 595 re f"),
            ContentObj(""),
            Obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
            Obj("<< /Type /Font /Subtype /TrueType /BaseFont /CustomFontNoEmbed /FontDescriptor 12 0 R /FirstChar 32 /LastChar 32 /Widths [500] /Encoding /WinAnsiEncoding >>"),
            StreamObj("/Type /XObject /Subtype /Image /Width 10 /Height 10 /ColorSpace /DeviceRGB /BitsPerComponent 8", imgData),
            Obj("<< /Type /FontDescriptor /FontName /CustomFontNoEmbed /Flags 4 >>")
        }
        File.WriteAllBytes(path, BuildPdf(objects, 1))
        Return path
    End Function

    Public Function CreateEncryptedPdf(path As String) As String
        Dim objects As New List(Of Byte()) From {
            Obj("<< /Type /Catalog /Pages 2 0 R >>"),
            Obj("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << >> >>"),
            ContentObj(""),
            Obj("<< /Filter /Standard /V 2 /R 3 /O (dummyowner) /U (dummyuser) /P -4 >>")
        }
        File.WriteAllBytes(path, BuildPdf(objects, 1, encryptNum:=5))
        Return path
    End Function

    ' ---- TIFF生成 ----
    Private Class TiffPageSpec
        Public Width As Integer
        Public Height As Integer
        Public Photometric As Integer
        Public Samples As Integer
        Public Dpi As Integer
        Public Fill As Byte
        Public WithIcc As Boolean
        Public ExtraSamples As Integer
    End Class

    Public Function CreateGoodTiff(path As String) As String
        Dim pages = {
            New TiffPageSpec With {.Width = 600, .Height = 800, .Photometric = 5, .Samples = 4, .Dpi = 300, .Fill = 60, .WithIcc = True},
            New TiffPageSpec With {.Width = 600, .Height = 800, .Photometric = 5, .Samples = 4, .Dpi = 300, .Fill = 80, .WithIcc = True}}
        File.WriteAllBytes(path, BuildTiff(pages))
        Return path
    End Function

    Public Function CreateBadTiff(path As String) As String
        Dim pages = {
            New TiffPageSpec With {.Width = 300, .Height = 400, .Photometric = 2, .Samples = 3, .Dpi = 72, .Fill = 255},
            New TiffPageSpec With {.Width = 200, .Height = 400, .Photometric = 2, .Samples = 3, .Dpi = 72, .Fill = 0}}
        File.WriteAllBytes(path, BuildTiff(pages))
        Return path
    End Function

    ' 詳細点検用: ICC・アルファ(ExtraSamples)付き
    Public Function CreateDetailTiff(path As String) As String
        Dim pages = {
            New TiffPageSpec With {.Width = 600, .Height = 800, .Photometric = 5, .Samples = 5, .Dpi = 350, .Fill = 50, .WithIcc = True, .ExtraSamples = 1}}
        File.WriteAllBytes(path, BuildTiff(pages))
        Return path
    End Function

    Private Function BuildTiff(pages As TiffPageSpec()) As Byte()
        Using ms As New MemoryStream()
            Dim bw As New BinaryWriter(ms)
            bw.Write(CByte(&H49)) : bw.Write(CByte(&H49)) ' II
            bw.Write(CUShort(42))
            bw.Write(CUInt(8)) ' 最初のIFD位置(後で上書き不要: 8固定で書く)
            For pi = 0 To pages.Length - 1
                Dim pg = pages(pi)
                Dim ifdStart = ms.Position
                Dim entries As New List(Of (Tag As Integer, Type As Integer, Count As Integer, Values As Byte()))
                Dim pixelBytes = pg.Width * pg.Height * pg.Samples
                ' IFDサイズを先に計算してデータ配置を決める
                Dim entryCount = 11 + If(pg.WithIcc, 1, 0) + If(pg.ExtraSamples > 0, 1, 0)
                Dim ifdSize = 2 + entryCount * 12 + 4
                Dim dataStart = ifdStart + ifdSize
                ' 外部データ: BitsPerSample(Samples個), XRes, YRes, ICC, 画素
                Dim bitsOffset = dataStart
                Dim xresOffset = bitsOffset + pg.Samples * 2
                Dim yresOffset = xresOffset + 8
                Dim iccOffset = yresOffset + 8
                Dim pixelOffset = iccOffset + If(pg.WithIcc, 16, 0)
                Dim nextIfd = If(pi < pages.Length - 1, pixelOffset + pixelBytes, 0)

                Dim addShort = Sub(tag As Integer, value As Integer)
                                   entries.Add((tag, 3, 1, BitConverter.GetBytes(CUShort(value)).Concat(New Byte() {0, 0}).ToArray()))
                               End Sub
                Dim addLong = Sub(tag As Integer, value As Long)
                                  entries.Add((tag, 4, 1, BitConverter.GetBytes(CUInt(value))))
                              End Sub
                Dim addOffset = Sub(tag As Integer, type As Integer, count As Integer, offset As Long)
                                    entries.Add((tag, type, count, BitConverter.GetBytes(CUInt(offset))))
                                End Sub

                addLong(256, pg.Width)
                addLong(257, pg.Height)
                addOffset(258, 3, pg.Samples, bitsOffset)
                addShort(259, 1)                 ' 無圧縮
                addShort(262, pg.Photometric)
                addLong(273, pixelOffset)        ' StripOffsets
                addShort(277, pg.Samples)
                addLong(278, pg.Height)          ' RowsPerStrip
                addLong(279, pixelBytes)         ' StripByteCounts
                addOffset(282, 5, 1, xresOffset) ' XResolution
                addOffset(283, 5, 1, yresOffset) ' YResolution
                ' 解像度単位は省略(既定inch)。entryCount計算と合わせるため296は入れない
                If pg.ExtraSamples > 0 Then addShort(338, 2)
                If pg.WithIcc Then addOffset(34675, 7, 16, iccOffset)

                entries = entries.OrderBy(Function(e) e.Tag).ToList()
                bw.Write(CUShort(entries.Count))
                For Each e In entries
                    bw.Write(CUShort(e.Tag))
                    bw.Write(CUShort(e.Type))
                    bw.Write(CUInt(e.Count))
                    bw.Write(e.Values)
                Next
                bw.Write(CUInt(nextIfd))
                ' 外部データ
                For i = 0 To pg.Samples - 1 : bw.Write(CUShort(8)) : Next
                bw.Write(CUInt(pg.Dpi)) : bw.Write(CUInt(1))
                bw.Write(CUInt(pg.Dpi)) : bw.Write(CUInt(1))
                If pg.WithIcc Then bw.Write(Encoding.ASCII.GetBytes("dummy-icc-profil"))
                Dim pixels(pixelBytes - 1) As Byte
                For i = 0 To pixels.Length - 1 : pixels(i) = pg.Fill : Next
                bw.Write(pixels)
            Next
            Return ms.ToArray()
        End Using
    End Function
End Module

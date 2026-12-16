Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.IO.Compression
Imports UglyToad.PdfPig

' PDFの読み取り専用点検。
' ページ数・サイズ・文字・画像は PdfPig(Apache-2.0)で読み、
' フォント埋め込み・色空間・暗号化・塗り足しボックスは生オブジェクト走査で補う。
' 元ファイルは一切変更しない(読み取り専用で開く)。
Public Module PdfInspector

    Private Const PtPerMm As Double = 72.0 / 25.4

    Public Function Inspect(path As String, preset As NyukoPreset) As InspectionReport
        Dim report As New InspectionReport With {
            .FileName = IO.Path.GetFileName(path), .Kind = "PDF"}
        Dim bytes = File.ReadAllBytes(path)
        Dim raw = Encoding.ASCII.GetString(bytes)

        ' --- 暗号化 ---
        If Regex.IsMatch(raw, "/Encrypt\s+\d+\s+\d+\s+R") OrElse raw.Contains("/Encrypt<<") OrElse raw.Contains("/Encrypt <<") Then
            report.Add(0, "暗号化", CheckStatus.Ng,
                       "PDFが暗号化(パスワード保護)されています。入稿先で開けない・印刷できない原因になります。",
                       "PDF作成ソフトでセキュリティ(パスワード)を解除して書き出し直してください。")
            Return report
        End If
        report.Add(0, "暗号化", CheckStatus.Ok, "暗号化されていません。")

        Dim pageSizes As New List(Of (W As Double, H As Double))
        Try
            Using doc = PdfDocument.Open(path)
                report.PageCount = doc.NumberOfPages
                For i = 1 To doc.NumberOfPages
                    Try
                        Dim page = doc.GetPage(i)
                        pageSizes.Add((CDbl(page.Width), CDbl(page.Height)))
                        InspectPage(page, preset, report)
                    Catch ex As Exception
                        report.Add(i, "読み取り", CheckStatus.Warn,
                                   $"このページの一部を読み取れませんでした: {ex.Message}",
                                   "フォントや内部構造に問題がある可能性があります。書き出し直して再点検してください。")
                    End Try
                Next
            End Using
        Catch ex As Exception
            report.Add(0, "読み取り", CheckStatus.Ng,
                       $"PDFを読み取れませんでした: {ex.Message}",
                       "ファイルが破損していないか、PDFとして書き出し直せるか確認してください。")
            Return report
        End Try

        ' --- ページサイズ混在 ---
        If pageSizes.Count > 1 Then
            Dim first = pageSizes(0)
            Dim mixed = pageSizes.Skip(1).Any(Function(s) Math.Abs(s.W - first.W) > 1.0 OrElse Math.Abs(s.H - first.H) > 1.0)
            If mixed Then
                Dim detail = String.Join("、", pageSizes.Select(
                    Function(s, i) $"{i + 1}p:{s.W / PtPerMm:F1}x{s.H / PtPerMm:F1}mm"))
                report.Add(0, "ページサイズ", CheckStatus.Ng,
                           $"ページサイズが混在しています({detail})。",
                           "全ページを同じ仕上がりサイズ+塗り足しで書き出し直してください。")
            Else
                report.Add(0, "ページサイズ", CheckStatus.Ok,
                           $"全{pageSizes.Count}ページ同じサイズ({first.W / PtPerMm:F1}x{first.H / PtPerMm:F1}mm)です。")
            End If
        End If

        InspectBlackFill(bytes, report)
        InspectBoxes(raw, pageSizes, preset, report)
        InspectFonts(raw, report)
        InspectColorSpaces(raw, preset, report)
        Return report
    End Function

    Private Sub InspectPage(page As Content.Page, preset As NyukoPreset, report As InspectionReport)
        Dim p = page.Number
        Dim text = If(page.Text, "").Trim()
        Dim images = page.GetImages().ToList()

        ' --- 白紙 / 黒ページ疑い ---
        If text.Length = 0 AndAlso images.Count = 0 Then
            report.Add(p, "白紙・黒ページ", CheckStatus.Warn,
                       "文字も画像も見つかりません。白紙ページの可能性があります(ベタ塗りのみのページは検出できない場合があります)。",
                       "意図した白紙でなければ、ページの書き出し漏れを確認してください。")
        Else
            report.Add(p, "白紙・黒ページ", CheckStatus.Ok,
                       $"内容があります(文字{text.Length}字、画像{images.Count}点)。")
        End If

        ' --- 画像解像度 ---
        For Each img In images
            Dim bounds = img.BoundingBox
            Dim widthPt = Math.Abs(CDbl(bounds.Width))
            Dim heightPt = Math.Abs(CDbl(bounds.Height))
            If widthPt < 1 OrElse heightPt < 1 Then Continue For
            Dim dpiX = img.WidthInSamples / (widthPt / 72.0)
            Dim dpiY = img.HeightInSamples / (heightPt / 72.0)
            Dim dpi = Math.Min(dpiX, dpiY)
            If dpi < preset.MinImageDpi * 0.75 Then
                report.Add(p, "画像解像度", CheckStatus.Ng,
                           $"画像({img.WidthInSamples}x{img.HeightInSamples}px)の実効解像度が約{dpi:F0}dpiで、基準{preset.MinImageDpi:F0}dpiを大きく下回っています。",
                           "高解像度の元画像に差し替えるか、配置サイズを小さくしてください。")
            ElseIf dpi < preset.MinImageDpi Then
                report.Add(p, "画像解像度", CheckStatus.Warn,
                           $"画像({img.WidthInSamples}x{img.HeightInSamples}px)の実効解像度が約{dpi:F0}dpiで、基準{preset.MinImageDpi:F0}dpi未満です。",
                           "印刷で粗く見える場合があります。高解像度画像への差し替えを検討してください。")
            Else
                report.Add(p, "画像解像度", CheckStatus.Ok,
                           $"画像({img.WidthInSamples}x{img.HeightInSamples}px)は約{dpi:F0}dpiで基準を満たしています。")
            End If
        Next
    End Sub

    ' TrimBox/BleedBox と MediaBox の差から塗り足しを推定する。
    Private Sub InspectBoxes(raw As String, pageSizes As List(Of (W As Double, H As Double)),
                             preset As NyukoPreset, report As InspectionReport)
        Dim trimMatches = Regex.Matches(raw, "/TrimBox\s*\[\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\]")
        Dim bleedMatches = Regex.Matches(raw, "/BleedBox\s*\[\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\]")
        Dim mediaMatches = Regex.Matches(raw, "/MediaBox\s*\[\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\]")

        If trimMatches.Count = 0 AndAlso bleedMatches.Count = 0 Then
            report.Add(0, "塗り足し", CheckStatus.Warn,
                       "TrimBox/BleedBoxが見つからず、塗り足しを確認できません。塗り足しなしで書き出されている可能性があります。",
                       $"書き出し時に塗り足し{preset.BleedMm:F0}mmを付けて、トンボ/裁ち落とし設定を確認してください。")
            Return
        End If

        ' 仕上がり(Trim)と版面(Media)の差を四辺の最小値で見る
        Dim count = Math.Min(trimMatches.Count, mediaMatches.Count)
        If count = 0 Then
            report.Add(0, "塗り足し", CheckStatus.Warn,
                       "BleedBoxはありますがTrimBoxとの比較ができませんでした。",
                       "入稿先の指定どおり塗り足しが付いているか目視でも確認してください。")
            Return
        End If
        Dim minBleedPt = Double.MaxValue
        For i = 0 To count - 1
            Dim t = BoxValues(trimMatches(i))
            Dim m = BoxValues(mediaMatches(i))
            minBleedPt = Math.Min(minBleedPt, Math.Min(Math.Min(t(0) - m(0), t(1) - m(1)),
                                                       Math.Min(m(2) - t(2), m(3) - t(3))))
        Next
        Dim bleedMm = minBleedPt / PtPerMm
        If bleedMm < preset.BleedMm - 0.2 Then
            report.Add(0, "塗り足し", CheckStatus.Ng,
                       $"塗り足しが約{bleedMm:F1}mmしかありません(基準{preset.BleedMm:F0}mm)。",
                       $"ドキュメント設定の裁ち落としを{preset.BleedMm:F0}mmにして書き出し直してください。")
        Else
            report.Add(0, "塗り足し", CheckStatus.Ok,
                       $"塗り足し約{bleedMm:F1}mmで基準({preset.BleedMm:F0}mm)を満たしています。")
        End If
    End Sub

    Private Function BoxValues(m As Match) As Double()
        Return {Double.Parse(m.Groups(1).Value, Globalization.CultureInfo.InvariantCulture),
                Double.Parse(m.Groups(2).Value, Globalization.CultureInfo.InvariantCulture),
                Double.Parse(m.Groups(3).Value, Globalization.CultureInfo.InvariantCulture),
                Double.Parse(m.Groups(4).Value, Globalization.CultureInfo.InvariantCulture)}
    End Function

    Private ReadOnly Standard14 As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "Helvetica", "Helvetica-Bold", "Helvetica-Oblique", "Helvetica-BoldOblique",
        "Times-Roman", "Times-Bold", "Times-Italic", "Times-BoldItalic",
        "Courier", "Courier-Bold", "Courier-Oblique", "Courier-BoldOblique",
        "Symbol", "ZapfDingbats"}

    Private Sub InspectFonts(raw As String, report As InspectionReport)
        Dim fonts = Regex.Matches(raw, "/BaseFont\s*/([^\s/<>\[\]()]+)") _
                         .Cast(Of Match)().Select(Function(m) m.Groups(1).Value) _
                         .Distinct().ToList()
        If fonts.Count = 0 Then
            report.Add(0, "フォント埋め込み", CheckStatus.Ok, "フォントが使われていません(画像のみ等)。")
            Return
        End If
        Dim embeddedCount = Regex.Matches(raw, "/FontFile[23]?\b").Count
        Dim needEmbed = fonts.Where(Function(f) Not Standard14.Contains(StripSubsetPrefix(f))).ToList()
        If needEmbed.Count = 0 Then
            report.Add(0, "フォント埋め込み", CheckStatus.Ok,
                       $"標準フォントのみ使用({String.Join("、", fonts)})で埋め込み不要です。")
        ElseIf embeddedCount >= needEmbed.Count Then
            report.Add(0, "フォント埋め込み", CheckStatus.Ok,
                       $"フォント{needEmbed.Count}種({String.Join("、", needEmbed)})に埋め込みデータがあります。")
        Else
            report.Add(0, "フォント埋め込み", CheckStatus.Ng,
                       $"フォント未埋め込みの疑いがあります(使用{needEmbed.Count}種: {String.Join("、", needEmbed)} / 埋め込みデータ{embeddedCount}件)。",
                       "PDF書き出しでフォント埋め込み(サブセット可)を有効にするか、文字をアウトライン化してください。")
        End If
    End Sub

    Private Function StripSubsetPrefix(name As String) As String
        Dim idx = name.IndexOf("+"c)
        Return If(idx >= 0 AndAlso idx <= 7, name.Substring(idx + 1), name)
    End Function

    Private Sub InspectColorSpaces(raw As String, preset As NyukoPreset, report As InspectionReport)
        Dim rgb = Regex.Matches(raw, "/DeviceRGB\b").Count
        Dim cmyk = Regex.Matches(raw, "/DeviceCMYK\b").Count
        Dim gray = Regex.Matches(raw, "/DeviceGray\b").Count
        If rgb > 0 Then
            Dim status = If(preset.RequireCmyk, CheckStatus.Ng, CheckStatus.Warn)
            report.Add(0, "色空間(RGB混入)", status,
                       $"RGB(DeviceRGB)が{rgb}件見つかりました。印刷入稿では色が変わる原因になります。",
                       "画像・色をCMYKに変換して書き出し直してください(入稿先がRGB入稿可の場合はそのままで構いません)。")
        ElseIf cmyk > 0 Then
            report.Add(0, "色空間(RGB混入)", CheckStatus.Ok,
                       $"CMYK(DeviceCMYK)が{cmyk}件、RGB混入はありません。")
        ElseIf gray > 0 Then
            report.Add(0, "色空間(RGB混入)", CheckStatus.Warn,
                       "グレースケール(DeviceGray)のみ見つかりました。カラー印刷のつもりなら確認してください。",
                       "カラー入稿の場合はCMYKで書き出し直してください。")
        Else
            report.Add(0, "色空間(RGB混入)", CheckStatus.Warn,
                       "色空間情報を確認できませんでした(圧縮された内部構造の可能性があります)。",
                       "書き出し設定がCMYKになっているか、作成ソフト側でも確認してください。")
        End If
    End Sub

    ' コンテンツストリーム(Flate圧縮含む)を展開し、全面黒ベタ塗りの疑いを探す。
    Private Sub InspectBlackFill(bytes As Byte(), report As InspectionReport)
        Dim content = ExtractStreamText(bytes)
        Dim blackRect = Regex.IsMatch(content, "(^|\s)0(\.0+)?\s+g\s+[\d.]+\s+[\d.]+\s+[\d.]+\s+[\d.]+\s+re\s+f") OrElse
                        Regex.IsMatch(content, "0\s+0\s+0\s+1(\.0+)?\s+k\s+[\d.]+\s+[\d.]+\s+[\d.]+\s+[\d.]+\s+re\s+f")
        If blackRect Then
            report.Add(0, "白紙・黒ページ", CheckStatus.Warn,
                       "黒ベタ塗り(0%グレー/CMYK K100%の矩形塗り)が見つかりました。黒ページの可能性があります。",
                       "意図した黒ベタでなければ、背景色・書き出し設定を確認してください。")
        End If
    End Sub

    Private Function ExtractStreamText(bytes As Byte()) As String
        Dim sb As New StringBuilder()
        Dim text = Encoding.ASCII.GetString(bytes)
        For Each m As Match In Regex.Matches(text, "stream\r?\n", RegexOptions.None)
            Dim start = m.Index + m.Length
            Dim endIdx = text.IndexOf("endstream", start, StringComparison.Ordinal)
            If endIdx < 0 Then Continue For
            Dim length = endIdx - start
            While length > 0 AndAlso (bytes(start + length - 1) = 10 OrElse bytes(start + length - 1) = 13)
                length -= 1
            End While
            Try
                Using ms As New MemoryStream(bytes, start, length)
                    Using zs As New ZLibStream(ms, CompressionMode.Decompress)
                        Using sr As New StreamReader(zs, Encoding.ASCII)
                            sb.AppendLine(sr.ReadToEnd())
                        End Using
                    End Using
                End Using
            Catch
                sb.AppendLine(text.Substring(start, Math.Min(length, 200000)))
            End Try
        Next
        Return sb.ToString()
    End Function
End Module

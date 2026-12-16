Imports System.IO
Imports System.Security.Cryptography
Imports System.Text

' 自動検証: テスト用PDF/TIFFを生成して点検結果(意図した出力)を検証する。
' 元ファイルが変更されないこと(ハッシュ一致)も確認する。
Public Module SelfTestRunner
    Private _pass As Integer
    Private _fail As Integer
    Private _log As New StringBuilder()

    Private Sub Check(name As String, condition As Boolean, Optional detail As String = "")
        If condition Then
            _pass += 1
            _log.AppendLine($"[合格] {name}")
        Else
            _fail += 1
            _log.AppendLine($"[不合格] {name} {detail}")
        End If
    End Sub

    Private Function HasItem(report As InspectionReport, categoryPart As String,
                             status As CheckStatus, Optional messagePart As String = "") As Boolean
        Return report.Items.Any(Function(i) i.Category.Contains(categoryPart) AndAlso
                                            i.Status = status AndAlso
                                            (messagePart = "" OrElse i.Message.Contains(messagePart)))
    End Function

    Private Function HashOf(path As String) As String
        Using sha = SHA256.Create()
            Return Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path)))
        End Using
    End Function

    Public Function Run(outputDir As String) As Integer
        _pass = 0 : _fail = 0 : _log = New StringBuilder()
        Directory.CreateDirectory(outputDir)
        Dim work = Path.Combine(outputDir, "testdata")
        Directory.CreateDirectory(work)
        Dim preset = NyukoPreset.Standard()

        ' --- 良いPDF ---
        Dim goodPdf = TestDataFactory.CreateGoodPdf(Path.Combine(work, "sample-good.pdf"))
        Dim hashBefore = HashOf(goodPdf)
        Dim r1 = Inspector.InspectFile(goodPdf, preset)
        Check("良いPDF: 2ページ", r1.PageCount = 2, r1.ToText())
        Check("良いPDF: サイズ混在なし○", HasItem(r1, "ページサイズ", CheckStatus.Ok), r1.ToText())
        Check("良いPDF: 塗り足し○", HasItem(r1, "塗り足し", CheckStatus.Ok), r1.ToText())
        Check("良いPDF: フォント埋め込み○", HasItem(r1, "フォント", CheckStatus.Ok), r1.ToText())
        Check("良いPDF: RGB混入なし○", HasItem(r1, "色空間", CheckStatus.Ok), r1.ToText())
        Check("良いPDF: 画像解像度○", HasItem(r1, "画像解像度", CheckStatus.Ok), r1.ToText())
        Check("良いPDF: ×なし", r1.NgCount = 0, r1.ToText())
        Check("元ファイル不変更(PDF)", HashOf(goodPdf) = hashBefore)

        ' --- 悪いPDF ---
        Dim badPdf = TestDataFactory.CreateBadPdf(Path.Combine(work, "sample-bad.pdf"))
        Dim r2 = Inspector.InspectFile(badPdf, preset)
        Check("悪いPDF: 3ページ", r2.PageCount = 3, r2.ToText())
        Check("悪いPDF: サイズ混在×", HasItem(r2, "ページサイズ", CheckStatus.Ng, "混在"), r2.ToText())
        Check("悪いPDF: 塗り足し確認不可△", HasItem(r2, "塗り足し", CheckStatus.Warn), r2.ToText())
        Check("悪いPDF: フォント未埋め込み×", HasItem(r2, "フォント", CheckStatus.Ng, "未埋め込み"), r2.ToText())
        Check("悪いPDF: RGB混入×", HasItem(r2, "色空間", CheckStatus.Ng, "RGB"), r2.ToText())
        Check("悪いPDF: 低解像度画像×", HasItem(r2, "画像解像度", CheckStatus.Ng), r2.ToText())
        Check("悪いPDF: 白紙△(3ページ)", r2.Items.Any(Function(i) i.Page = 3 AndAlso i.Category.Contains("白紙") AndAlso i.Status = CheckStatus.Warn), r2.ToText())
        Check("悪いPDF: 黒ベタ△", HasItem(r2, "白紙", CheckStatus.Warn, "黒ベタ"), r2.ToText())
        Check("悪いPDF: 直し方が付く", r2.Items.Where(Function(i) i.Status = CheckStatus.Ng).All(Function(i) i.Fix <> ""), r2.ToText())

        ' --- 暗号化PDF ---
        Dim encPdf = TestDataFactory.CreateEncryptedPdf(Path.Combine(work, "sample-encrypted.pdf"))
        Dim r3 = Inspector.InspectFile(encPdf, preset)
        Check("暗号化PDF: ×検出", HasItem(r3, "暗号化", CheckStatus.Ng), r3.ToText())

        ' --- 良いTIFF ---
        Dim goodTiff = TestDataFactory.CreateGoodTiff(Path.Combine(work, "sample-good.tif"))
        Dim tiffHash = HashOf(goodTiff)
        Dim r4 = Inspector.InspectFile(goodTiff, preset)
        Check("良いTIFF: 2ページ", r4.PageCount = 2, r4.ToText())
        Check("良いTIFF: 解像度○", HasItem(r4, "解像度", CheckStatus.Ok, "300dpi"), r4.ToText())
        Check("良いTIFF: CMYK○", HasItem(r4, "色空間", CheckStatus.Ok, "CMYK"), r4.ToText())
        Check("良いTIFF: ×なし", r4.NgCount = 0, r4.ToText())
        Check("元ファイル不変更(TIFF)", HashOf(goodTiff) = tiffHash)

        ' --- 悪いTIFF ---
        Dim badTiff = TestDataFactory.CreateBadTiff(Path.Combine(work, "sample-bad.tif"))
        Dim r5 = Inspector.InspectFile(badTiff, preset)
        Check("悪いTIFF: サイズ混在×", HasItem(r5, "ページサイズ", CheckStatus.Ng, "混在"), r5.ToText())
        Check("悪いTIFF: 低解像度×", HasItem(r5, "解像度", CheckStatus.Ng, "72dpi"), r5.ToText())
        Check("悪いTIFF: RGB×", HasItem(r5, "色空間", CheckStatus.Ng, "RGB"), r5.ToText())
        Check("悪いTIFF: 白紙△", HasItem(r5, "白紙", CheckStatus.Warn, "真っ白"), r5.ToText())
        Check("悪いTIFF: 黒ページ△", HasItem(r5, "白紙", CheckStatus.Warn, "真っ黒"), r5.ToText())

        ' --- 未対応形式 ---
        Dim txtPath = Path.Combine(work, "sample.txt")
        File.WriteAllText(txtPath, "dummy")
        Dim r6 = Inspector.InspectFile(txtPath, preset)
        Check("未対応形式: ×", HasItem(r6, "形式", CheckStatus.Ng), r6.ToText())

        ' レポート文字列の形式
        Check("レポートに○△×とページ番号", r2.ToText().Contains("×") AndAlso r2.ToText().Contains("3ページ"), r2.ToText())

        Dim summary = $"selftest (無料版): {_pass}件合格 / {_fail}件不合格"
        _log.AppendLine(summary)
        File.WriteAllText(Path.Combine(outputDir, "selftest-report.txt"),
                          _log.ToString(), New UTF8Encoding(False))
        Console.WriteLine(summary)
        Return If(_fail = 0, 0, 1)
    End Function
End Module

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

        ' --- 名前付きプリセット(hub487) ---
        Dim storePath = Path.Combine(work, "presets-test.json")
        If File.Exists(storePath) Then File.Delete(storePath)
        Dim store As New PresetStore(storePath)
        Check("プリセット: 初期状態は空", store.LoadAll().Count = 0)
        Dim presetA As New NyukoPreset With {.Name = "印刷所A", .BleedMm = 5.0, .MinImageDpi = 350,
                                             .RequireCmyk = True, .ExpectedWidthMm = 182, .ExpectedHeightMm = 257}
        Check("プリセット: 保存できる", store.Save(presetA) = "")
        Check("プリセット: 同名は重複エラー", store.Save(presetA).Contains("既にあります"))
        Check("プリセット: 同名は上書きできる", store.Save(presetA, overwrite:=True) = "")
        Check("プリセット: 名前なしはエラー", store.Save(New NyukoPreset With {.Name = "  "}) <> "")
        Check("プリセット: 塗り足し範囲外はエラー", store.Save(New NyukoPreset With {.Name = "bad1", .BleedMm = -1}) <> "")
        Check("プリセット: 解像度範囲外はエラー", store.Save(New NyukoPreset With {.Name = "bad2", .MinImageDpi = 0}) <> "")
        Check("プリセット: 想定幅範囲外はエラー", store.Save(New NyukoPreset With {.Name = "bad3", .ExpectedWidthMm = -10}) <> "")
        Dim presetB As New NyukoPreset With {.Name = "印刷所B", .BleedMm = 3.0, .MinImageDpi = 300, .RequireCmyk = False}
        Check("プリセット: 2件目を保存できる", store.Save(presetB) = "")
        Check("プリセット: 2件読み込める", store.LoadAll().Count = 2)
        Dim loaded As NyukoPreset = Nothing
        Check("プリセット: 名前で読み込める", store.TryLoad("印刷所A", loaded) = "" AndAlso loaded IsNot Nothing)
        Check("プリセット: 読み込み値が一致する",
              loaded IsNot Nothing AndAlso loaded.BleedMm = 5.0 AndAlso loaded.MinImageDpi = 350 AndAlso
              loaded.ExpectedWidthMm = 182 AndAlso loaded.ExpectedHeightMm = 257 AndAlso loaded.RequireCmyk)
        Check("プリセット: 大文字小文字を区別せず読み込める", store.TryLoad("印刷所a", loaded) = "")
        Check("プリセット: 存在しない名前はエラー", store.TryLoad("存在しない", loaded) <> "" AndAlso loaded Is Nothing)
        Dim store2 As New PresetStore(storePath)
        Check("プリセット: 別インスタンスでも永続化されている", store2.LoadAll().Count = 2)
        Check("プリセット: JSONファイルが存在する", File.Exists(storePath) AndAlso File.ReadAllText(storePath).Contains("印刷所A"))
        Dim std = PresetStore.ResetToStandard()
        Check("プリセット: 初期値は標準(塗り足し3mm/300dpi/CMYK必須/サイズ指定なし)",
              std.BleedMm = 3.0 AndAlso std.MinImageDpi = 300 AndAlso std.RequireCmyk AndAlso
              std.ExpectedWidthMm = 0 AndAlso std.ExpectedHeightMm = 0)
        Dim r7 = Inspector.InspectFile(goodPdf, presetA)
        Check("プリセット: 読み込んだ基準で点検できる", r7 IsNot Nothing AndAlso r7.Items.Count > 0, r7.ToText())

        Dim summary = $"selftest (無料版): {_pass}件合格 / {_fail}件不合格"
        _log.AppendLine(summary)
        File.WriteAllText(Path.Combine(outputDir, "selftest-report.txt"),
                          _log.ToString(), New UTF8Encoding(False))
        Console.WriteLine(summary)
        Return If(_fail = 0, 0, 1)
    End Function
End Module

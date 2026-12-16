Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

' 無料版メイン画面: 単一ファイル点検と画面レポート。
Public Class MainForm
    Inherits Form

    Private ReadOnly _pathBox As New TextBox()
    Private ReadOnly _summaryLabel As New Label()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _detailBox As New TextBox()

    Public Sub New()
        Text = "PDF・TIFF入稿点検工房 (無料版)"
        Size = New Size(980, 680)
        MinimumSize = New Size(760, 520)
        Font = New Font("Yu Gothic UI", 10)
        AllowDrop = True

        Dim top As New FlowLayoutPanel With {
            .Dock = DockStyle.Top, .Height = 44, .Padding = New Padding(8)}
        _pathBox.Width = 560
        _pathBox.PlaceholderText = "PDFまたはTIFFファイルをドラッグ&ドロップ、または選択してください"
        Dim browseBtn As New Button With {.Text = "ファイル選択", .AutoSize = True}
        AddHandler browseBtn.Click, AddressOf OnBrowse
        Dim checkBtn As New Button With {.Text = "点検する", .AutoSize = True}
        AddHandler checkBtn.Click, Sub() RunInspection()
        top.Controls.AddRange({_pathBox, browseBtn, checkBtn})

        _summaryLabel.Dock = DockStyle.Top
        _summaryLabel.Height = 30
        _summaryLabel.Padding = New Padding(10, 4, 0, 0)
        _summaryLabel.Font = New Font("Yu Gothic UI", 11, FontStyle.Bold)
        _summaryLabel.Text = "入稿前に、ページサイズ・塗り足し・解像度・RGB混入・フォント埋め込み・白紙/黒ページ・暗号化を点検します(読み取り専用)。"

        _grid.Dock = DockStyle.Fill
        _grid.ReadOnly = True
        _grid.AllowUserToAddRows = False
        _grid.RowHeadersVisible = False
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        _grid.Columns.Add("mark", "判定")
        _grid.Columns.Add("page", "ページ")
        _grid.Columns.Add("category", "項目")
        _grid.Columns.Add("message", "内容")
        _grid.Columns(0).FillWeight = 8
        _grid.Columns(1).FillWeight = 12
        _grid.Columns(2).FillWeight = 20
        _grid.Columns(3).FillWeight = 60
        AddHandler _grid.SelectionChanged, AddressOf OnSelectionChanged

        _detailBox.Dock = DockStyle.Bottom
        _detailBox.Height = 84
        _detailBox.Multiline = True
        _detailBox.ReadOnly = True
        _detailBox.ScrollBars = ScrollBars.Vertical
        _detailBox.Text = "行を選ぶと直し方を表示します。有料版ではフォルダ一括点検・入稿先プリセット・レポートPDF/CSV出力・TIFF詳細点検が使えます。"

        Controls.Add(_grid)
        Controls.Add(_detailBox)
        Controls.Add(_summaryLabel)
        Controls.Add(top)

        AddHandler DragEnter, Sub(sender, e)
                                  If e.Data.GetDataPresent(DataFormats.FileDrop) Then
                                      e.Effect = DragDropEffects.Copy
                                  End If
                              End Sub
        AddHandler DragDrop, Sub(sender, e)
                                 Dim files = CType(e.Data.GetData(DataFormats.FileDrop), String())
                                 If files.Length > 0 Then
                                     _pathBox.Text = files(0)
                                     RunInspection()
                                 End If
                             End Sub
    End Sub

    Private Sub OnBrowse(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog()
            dlg.Filter = "PDF/TIFF|*.pdf;*.tif;*.tiff|すべてのファイル|*.*"
            If dlg.ShowDialog() = DialogResult.OK Then
                _pathBox.Text = dlg.FileName
                RunInspection()
            End If
        End Using
    End Sub

    Public Sub RunInspection()
        Dim path = _pathBox.Text.Trim()
        If path = "" OrElse Not File.Exists(path) Then
            MessageBox.Show("点検するPDF/TIFFファイルを選んでください。", "確認",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim report = Inspector.InspectFile(path, NyukoPreset.Standard())
        ShowReport(report)
    End Sub

    Public Sub ShowReport(report As InspectionReport)
        _summaryLabel.Text = $"{report.FileName}({report.Kind}、{report.PageCount}ページ) 判定: {report.Summary}"
        _grid.Rows.Clear()
        For Each item In report.Items
            Dim rowIndex = _grid.Rows.Add(item.Mark, item.PageLabel, item.Category, item.Message)
            Dim row = _grid.Rows(rowIndex)
            row.Tag = item
            Select Case item.Status
                Case CheckStatus.Ng
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 225, 225)
                Case CheckStatus.Warn
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 245, 205)
                Case Else
                    row.DefaultCellStyle.BackColor = Color.FromArgb(228, 245, 228)
            End Select
        Next
    End Sub

    Private Sub OnSelectionChanged(sender As Object, e As EventArgs)
        If _grid.CurrentRow Is Nothing Then Return
        Dim item = TryCast(_grid.CurrentRow.Tag, CheckItem)
        If item Is Nothing Then Return
        _detailBox.Text = $"{item.Mark} [{item.PageLabel}] {item.Category}: {item.Message}" &
                          If(item.Fix <> "", vbCrLf & "直し方: " & item.Fix, "")
    End Sub

    ' 商品画像用のデモ表示(ダミーファイル名・サンプルレポート)。
    Public Sub LoadDemo()
        _pathBox.Text = "sample-nyuko.pdf"
        Dim report As New InspectionReport With {
            .FileName = "sample-nyuko.pdf", .Kind = "PDF", .PageCount = 16}
        report.Add(0, "暗号化", CheckStatus.Ok, "暗号化されていません。")
        report.Add(0, "ページサイズ", CheckStatus.Ok, "全16ページ同じサイズ(188.0x263.0mm)です。")
        report.Add(0, "塗り足し", CheckStatus.Ok, "塗り足し約3.0mmで基準(3mm)を満たしています。")
        report.Add(0, "フォント埋め込み", CheckStatus.Ng,
                   "フォント未埋め込みの疑いがあります(使用2種: SampleMincho、SampleGothic / 埋め込みデータ1件)。",
                   "PDF書き出しでフォント埋め込み(サブセット可)を有効にするか、文字をアウトライン化してください。")
        report.Add(0, "色空間(RGB混入)", CheckStatus.Ng,
                   "RGB(DeviceRGB)が3件見つかりました。印刷入稿では色が変わる原因になります。",
                   "画像・色をCMYKに変換して書き出し直してください。")
        report.Add(5, "画像解像度", CheckStatus.Warn,
                   "画像(1200x900px)の実効解像度が約240dpiで、基準300dpi未満です。",
                   "高解像度画像への差し替えを検討してください。")
        report.Add(9, "白紙・黒ページ", CheckStatus.Warn,
                   "文字も画像も見つかりません。白紙ページの可能性があります。",
                   "意図した白紙でなければ、ページの書き出し漏れを確認してください。")
        report.Add(12, "画像解像度", CheckStatus.Ok,
                   "画像(2480x3508px)は約350dpiで基準を満たしています。")
        ShowReport(report)
    End Sub
End Class

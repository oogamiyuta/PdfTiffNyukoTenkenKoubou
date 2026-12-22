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

    ' 名前付きプリセット(hub487): 点検基準の保存・読み込み・初期値リセット
    Private ReadOnly _presetStore As New PresetStore()
    Private ReadOnly _presetBox As New ComboBox()
    Private ReadOnly _presetNameBox As New TextBox()
    Private ReadOnly _bleedBox As New NumericUpDown()
    Private ReadOnly _dpiBox As New NumericUpDown()
    Private ReadOnly _cmykBox As New CheckBox()
    Private ReadOnly _widthBox As New NumericUpDown()
    Private ReadOnly _heightBox As New NumericUpDown()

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

        ' プリセット操作行: 保存済みプリセットの読み込み、現在の点検基準の保存、初期値リセット
        Dim presetPanel As New FlowLayoutPanel With {
            .Dock = DockStyle.Top, .Height = 104, .Padding = New Padding(8),
            .WrapContents = True}
        _presetBox.Width = 180
        _presetBox.DropDownStyle = ComboBoxStyle.DropDown
        _presetNameBox.Width = 150
        _presetNameBox.PlaceholderText = "プリセット名"
        Dim loadPresetBtn As New Button With {.Text = "読み込み", .AutoSize = True}
        AddHandler loadPresetBtn.Click, AddressOf OnLoadPreset
        Dim savePresetBtn As New Button With {.Text = "プリセット保存", .AutoSize = True}
        AddHandler savePresetBtn.Click, AddressOf OnSavePreset
        Dim resetPresetBtn As New Button With {.Text = "初期値に戻す", .AutoSize = True}
        AddHandler resetPresetBtn.Click, AddressOf OnResetPreset
        _bleedBox.Minimum = 0 : _bleedBox.Maximum = 50 : _bleedBox.DecimalPlaces = 1
        _bleedBox.Increment = 0.5D : _bleedBox.Width = 64 : _bleedBox.Value = 3D
        _dpiBox.Minimum = 1 : _dpiBox.Maximum = 2400 : _dpiBox.Width = 72 : _dpiBox.Value = 300D
        _cmykBox.Text = "RGB混入を×にする" : _cmykBox.AutoSize = True : _cmykBox.Checked = True
        _widthBox.Minimum = 0 : _widthBox.Maximum = 5000 : _widthBox.Width = 72
        _heightBox.Minimum = 0 : _heightBox.Maximum = 5000 : _heightBox.Width = 72
        presetPanel.Controls.AddRange({
            New Label With {.Text = "プリセット:", .AutoSize = True, .Margin = New Padding(0, 6, 0, 0)},
            _presetBox, loadPresetBtn,
            New Label With {.Text = "名前:", .AutoSize = True, .Margin = New Padding(12, 6, 0, 0)},
            _presetNameBox, savePresetBtn, resetPresetBtn,
            New Label With {.Text = "塗り足し(mm):", .AutoSize = True, .Margin = New Padding(0, 6, 0, 0)},
            _bleedBox,
            New Label With {.Text = "最低解像度(dpi):", .AutoSize = True, .Margin = New Padding(12, 6, 0, 0)},
            _dpiBox, _cmykBox,
            New Label With {.Text = "想定幅(mm):", .AutoSize = True, .Margin = New Padding(12, 6, 0, 0)},
            _widthBox,
            New Label With {.Text = "想定高さ(mm):", .AutoSize = True, .Margin = New Padding(12, 6, 0, 0)},
            _heightBox})
        RefreshPresetList("")
        ApplyPreset(NyukoPreset.Standard())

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
        _detailBox.Text = "行を選ぶと直し方を表示します。有料版ではフォルダ一括点検・レポートPDF/CSV出力・TIFF詳細点検が使えます。"

        Controls.Add(_grid)
        Controls.Add(_detailBox)
        Controls.Add(_summaryLabel)
        Controls.Add(presetPanel)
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
        Dim preset = BuildCurrentPreset()
        Dim err = PresetRules.Validate(preset)
        If err <> "" Then
            MessageBox.Show(err, "プリセットの確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If
        Dim report = Inspector.InspectFile(path, preset)
        ShowReport(report)
    End Sub

    ' 画面の入力値から現在の点検基準(プリセット)を組み立てる。
    Public Function BuildCurrentPreset() As NyukoPreset
        Dim name = _presetNameBox.Text.Trim()
        If name = "" Then name = _presetBox.Text.Trim()
        If name = "" Then name = "標準(汎用)"
        Return New NyukoPreset With {
            .Name = name,
            .BleedMm = CDbl(_bleedBox.Value),
            .MinImageDpi = CDbl(_dpiBox.Value),
            .RequireCmyk = _cmykBox.Checked,
            .ExpectedWidthMm = CDbl(_widthBox.Value),
            .ExpectedHeightMm = CDbl(_heightBox.Value)}
    End Function

    ' プリセットの値を画面の入力欄へ反映する。
    Public Sub ApplyPreset(preset As NyukoPreset)
        If preset Is Nothing Then Return
        _presetNameBox.Text = preset.Name
        _presetBox.Text = preset.Name
        _bleedBox.Value = CDec(Math.Min(Math.Max(preset.BleedMm, 0), 50))
        _dpiBox.Value = CDec(Math.Min(Math.Max(preset.MinImageDpi, 1), 2400))
        _cmykBox.Checked = preset.RequireCmyk
        _widthBox.Value = CDec(Math.Min(Math.Max(preset.ExpectedWidthMm, 0), 5000))
        _heightBox.Value = CDec(Math.Min(Math.Max(preset.ExpectedHeightMm, 0), 5000))
    End Sub

    Private Sub RefreshPresetList(selectedName As String)
        Try
            _presetBox.Items.Clear()
            For Each p In _presetStore.LoadAll()
                _presetBox.Items.Add(p.Name)
            Next
            If selectedName <> "" Then _presetBox.Text = selectedName
        Catch ex As Exception
            Diagnostics.SaveCrashLog(ex)
        End Try
    End Sub

    Private Sub OnSavePreset(sender As Object, e As EventArgs)
        Try
            Dim preset = BuildCurrentPreset()
            Dim err = _presetStore.Save(preset)
            If err <> "" AndAlso err.Contains("既にあります") Then
                If MessageBox.Show(err & vbCrLf & "上書きしますか?", "プリセット保存",
                                   MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
                    err = _presetStore.Save(preset, overwrite:=True)
                Else
                    Return
                End If
            End If
            If err <> "" Then
                MessageBox.Show(err, "プリセット保存", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            RefreshPresetList(preset.Name)
            MessageBox.Show($"プリセット「{preset.Name}」を保存しました。", "プリセット保存",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            Diagnostics.SaveCrashLog(ex)
            MessageBox.Show($"プリセットの保存に失敗しました: {ex.Message}", "プリセット保存",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub OnLoadPreset(sender As Object, e As EventArgs)
        Try
            Dim preset As NyukoPreset = Nothing
            Dim err = _presetStore.TryLoad(_presetBox.Text.Trim(), preset)
            If err <> "" Then
                MessageBox.Show(err, "プリセット読み込み", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            ApplyPreset(preset)
            _summaryLabel.Text = $"プリセット「{preset.Name}」を読み込みました。ファイルを選んで点検してください。"
        Catch ex As Exception
            Diagnostics.SaveCrashLog(ex)
            MessageBox.Show($"プリセットの読み込みに失敗しました: {ex.Message}", "プリセット読み込み",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub OnResetPreset(sender As Object, e As EventArgs)
        Try
            ApplyPreset(PresetStore.ResetToStandard())
            _summaryLabel.Text = "点検基準を初期値(標準プリセット)に戻しました。保存済みプリセットは変更されていません。"
        Catch ex As Exception
            Diagnostics.SaveCrashLog(ex)
            MessageBox.Show($"初期値へのリセットに失敗しました: {ex.Message}", "プリセット",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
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

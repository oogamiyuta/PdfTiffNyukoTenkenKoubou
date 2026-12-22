Imports System.IO
Imports System.Text.Encodings.Web
Imports System.Text.Json

' 点検プリセットの検証ルール。UIに依存しない。
' 戻り値はエラーメッセージ(空文字=問題なし)。
Public Module PresetRules
    Public Function Validate(preset As NyukoPreset) As String
        If preset Is Nothing Then Return "プリセットが指定されていません。"
        If String.IsNullOrWhiteSpace(preset.Name) Then Return "プリセット名を入力してください。"
        If preset.Name.Trim().Length > 50 Then Return "プリセット名は50文字以内にしてください。"
        If preset.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 Then
            Return "プリセット名に使えない文字が含まれています。"
        End If
        If Double.IsNaN(preset.BleedMm) OrElse Double.IsInfinity(preset.BleedMm) OrElse
           preset.BleedMm < 0 OrElse preset.BleedMm > 50 Then
            Return "塗り足しは0から50mmの範囲で指定してください。"
        End If
        If Double.IsNaN(preset.MinImageDpi) OrElse Double.IsInfinity(preset.MinImageDpi) OrElse
           preset.MinImageDpi < 1 OrElse preset.MinImageDpi > 2400 Then
            Return "最低解像度は1から2400dpiの範囲で指定してください。"
        End If
        If Double.IsNaN(preset.ExpectedWidthMm) OrElse Double.IsInfinity(preset.ExpectedWidthMm) OrElse
           preset.ExpectedWidthMm < 0 OrElse preset.ExpectedWidthMm > 5000 Then
            Return "想定ページ幅は0(指定なし)から5000mmの範囲で指定してください。"
        End If
        If Double.IsNaN(preset.ExpectedHeightMm) OrElse Double.IsInfinity(preset.ExpectedHeightMm) OrElse
           preset.ExpectedHeightMm < 0 OrElse preset.ExpectedHeightMm > 5000 Then
            Return "想定ページ高さは0(指定なし)から5000mmの範囲で指定してください。"
        End If
        Return ""
    End Function
End Module

' 名前付きプリセットを単一JSONファイルへ保存・読み込みするストア。UIに依存しない。
' 保存先: %LocalAppData%\PdfTiffNyukoTenkenKoubou\presets.json(テスト時は差し替え可能)。
Public Class PresetStore
    Private ReadOnly _filePath As String

    Public Sub New(Optional filePath As String = Nothing)
        _filePath = If(String.IsNullOrEmpty(filePath),
                       Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    "PdfTiffNyukoTenkenKoubou", "presets.json"),
                       filePath)
    End Sub

    Public ReadOnly Property FilePath As String
        Get
            Return _filePath
        End Get
    End Property

    Private Shared Sub LogError(ex As Exception)
        Try
            Diagnostics.SaveCrashLog(ex)
        Catch
            ' ログ保存の失敗は本処理に影響させない
        End Try
    End Sub

    ' 保存済みプリセットをすべて読み込む。ファイルが無い・壊れている場合は空リストを返す。
    Public Function LoadAll() As List(Of NyukoPreset)
        Try
            If Not File.Exists(_filePath) Then Return New List(Of NyukoPreset)()
            Dim json = File.ReadAllText(_filePath)
            If String.IsNullOrWhiteSpace(json) Then Return New List(Of NyukoPreset)()
            Dim list = JsonSerializer.Deserialize(Of List(Of NyukoPreset))(json)
            Return If(list, New List(Of NyukoPreset)())
        Catch ex As Exception
            LogError(ex)
            Return New List(Of NyukoPreset)()
        End Try
    End Function

    ' プリセットを保存する。戻り値はエラーメッセージ(空文字=成功)。
    ' 同名(大文字小文字を区別しない)が既にある場合は overwrite=True のときだけ上書きする。
    Public Function Save(preset As NyukoPreset, Optional overwrite As Boolean = False) As String
        Dim err = PresetRules.Validate(preset)
        If err <> "" Then Return err
        Try
            Dim list = LoadAll()
            Dim idx = list.FindIndex(Function(p) String.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase))
            If idx >= 0 AndAlso Not overwrite Then
                Return $"同じ名前のプリセット「{preset.Name}」が既にあります。"
            End If
            Dim copy As New NyukoPreset With {
                .Name = preset.Name.Trim(),
                .BleedMm = preset.BleedMm,
                .MinImageDpi = preset.MinImageDpi,
                .RequireCmyk = preset.RequireCmyk,
                .ExpectedWidthMm = preset.ExpectedWidthMm,
                .ExpectedHeightMm = preset.ExpectedHeightMm}
            If idx >= 0 Then list(idx) = copy Else list.Add(copy)
            WriteAll(list)
            Return ""
        Catch ex As Exception
            LogError(ex)
            Return $"プリセットの保存に失敗しました: {ex.Message}"
        End Try
    End Function

    ' 名前でプリセットを取得する。戻り値はエラーメッセージ(空文字=成功)。
    Public Function TryLoad(name As String, ByRef preset As NyukoPreset) As String
        preset = Nothing
        If String.IsNullOrWhiteSpace(name) Then Return "プリセット名を指定してください。"
        Try
            Dim found = LoadAll().FirstOrDefault(
                Function(p) String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            If found Is Nothing Then Return $"プリセット「{name}」が見つかりません。"
            preset = found
            Return ""
        Catch ex As Exception
            LogError(ex)
            Return $"プリセットの読み込みに失敗しました: {ex.Message}"
        End Try
    End Function

    ' 初期値(標準プリセット)に戻すための値を返す。保存済みプリセットは変更しない。
    Public Shared Function ResetToStandard() As NyukoPreset
        Return NyukoPreset.Standard()
    End Function

    Private Sub WriteAll(list As List(Of NyukoPreset))
        Dim dir = Path.GetDirectoryName(_filePath)
        If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
        Dim tmp = _filePath & ".tmp"
        Dim json = JsonSerializer.Serialize(list, New JsonSerializerOptions With {
            .WriteIndented = True, .Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping})
        File.WriteAllText(tmp, json, New Text.UTF8Encoding(False))
        File.Move(tmp, _filePath, True)
    End Sub
End Class

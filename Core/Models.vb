Imports System.Text

' 点検結果モデル(無料版・有料版共通)。UIに依存しない。
Public Enum CheckStatus
    Ok      ' ○
    Warn    ' △
    Ng      ' ×
End Enum

Public Class CheckItem
    Public Property Page As Integer          ' 0=ファイル全体、1以上=ページ番号
    Public Property Category As String = ""
    Public Property Status As CheckStatus
    Public Property Message As String = ""
    Public Property Fix As String = ""       ' 直し方

    Public ReadOnly Property Mark As String
        Get
            Select Case Status
                Case CheckStatus.Ok : Return "○"
                Case CheckStatus.Warn : Return "△"
                Case Else : Return "×"
            End Select
        End Get
    End Property

    Public ReadOnly Property PageLabel As String
        Get
            Return If(Page <= 0, "全体", Page.ToString() & "ページ")
        End Get
    End Property
End Class

Public Class InspectionReport
    Public Property FileName As String = ""
    Public Property Kind As String = ""      ' PDF / TIFF
    Public Property PageCount As Integer
    Public Property Items As New List(Of CheckItem)

    Public Sub Add(page As Integer, category As String, status As CheckStatus,
                   message As String, Optional fix As String = "")
        Items.Add(New CheckItem With {.Page = page, .Category = category,
                                      .Status = status, .Message = message, .Fix = fix})
    End Sub

    Public ReadOnly Property OkCount As Integer
        Get
            Return Items.Where(Function(i) i.Status = CheckStatus.Ok).Count()
        End Get
    End Property

    Public ReadOnly Property WarnCount As Integer
        Get
            Return Items.Where(Function(i) i.Status = CheckStatus.Warn).Count()
        End Get
    End Property

    Public ReadOnly Property NgCount As Integer
        Get
            Return Items.Where(Function(i) i.Status = CheckStatus.Ng).Count()
        End Get
    End Property

    Public ReadOnly Property Summary As String
        Get
            Return $"○{OkCount}件 / △{WarnCount}件 / ×{NgCount}件"
        End Get
    End Property

    Public Function ToText() As String
        Dim sb As New StringBuilder()
        sb.AppendLine($"ファイル: {FileName}({Kind}、{PageCount}ページ)")
        sb.AppendLine($"判定: {Summary}")
        For Each item In Items
            sb.AppendLine($"{item.Mark} [{item.PageLabel}] {item.Category}: {item.Message}")
            If item.Fix <> "" Then sb.AppendLine($"    直し方: {item.Fix}")
        Next
        Return sb.ToString()
    End Function
End Class

' 入稿先プリセット。名前付きプリセットとして保存・切り替えできる(PresetStore、hub487)。
Public Class NyukoPreset
    Public Property Name As String = "標準(汎用)"
    Public Property BleedMm As Double = 3.0          ' 必要な塗り足し(mm)
    Public Property MinImageDpi As Double = 300      ' 画像・TIFFの最低解像度
    Public Property RequireCmyk As Boolean = True    ' RGB混入を×にするか
    Public Property ExpectedWidthMm As Double = 0    ' 0=指定なし
    Public Property ExpectedHeightMm As Double = 0

    Public Shared Function Standard() As NyukoPreset
        Return New NyukoPreset()
    End Function
End Class

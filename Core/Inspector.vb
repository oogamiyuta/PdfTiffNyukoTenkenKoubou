Imports System.IO

' 拡張子でPDF/TIFFへ振り分ける入口。読み取り専用。
Public Module Inspector
    Public Function InspectFile(path As String, preset As NyukoPreset) As InspectionReport
        Dim ext = IO.Path.GetExtension(path).ToLowerInvariant()
        Select Case ext
            Case ".pdf"
                Return PdfInspector.Inspect(path, preset)
            Case ".tif", ".tiff"
                Return TiffInspector.Inspect(path, preset)
            Case Else
                Dim report As New InspectionReport With {
                    .FileName = IO.Path.GetFileName(path), .Kind = "不明"}
                report.Add(0, "形式", CheckStatus.Ng,
                           $"対応していない形式です({ext})。PDFまたはTIFFを選んでください。",
                           "PDF(.pdf)かTIFF(.tif/.tiff)で書き出し直してください。")
                Return report
        End Select
    End Function

    Public Function IsSupported(path As String) As Boolean
        Dim ext = IO.Path.GetExtension(path).ToLowerInvariant()
        Return ext = ".pdf" OrElse ext = ".tif" OrElse ext = ".tiff"
    End Function
End Module

Public Module Diagnostics
    Public Function SaveCrashLog(ex As Exception) As String
        Try
            Dim dir = IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PdfTiffNyukoTenkenKoubou")
            Directory.CreateDirectory(dir)
            Dim path = IO.Path.Combine(dir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.log")
            File.WriteAllText(path, ex.ToString())
            Return path
        Catch
            Return ""
        End Try
    End Function
End Module

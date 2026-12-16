Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.Windows.Forms

Public Module Program

    ' 通常起動: GUIを表示(無料版)。
    ' --selftest [出力フォルダ]: 自動検証を実行し、合否で終了コードを返す(0=全合格)。
    ' --demo-screenshot <png>: デモ画面を描画してPNG保存(商品画像用、フォーカスを奪わない)。
    <STAThread>
    Public Function Main(args As String()) As Integer
        Dim selfTestDir As String = Nothing
        Dim screenshotPath As String = Nothing
        Dim i As Integer = 0
        While i < args.Length
            Select Case args(i).ToLowerInvariant()
                Case "--selftest"
                    selfTestDir = If(i + 1 < args.Length AndAlso Not args(i + 1).StartsWith("--"),
                                     args(i + 1), "selftest-output")
                    i += 1
                Case "--demo-screenshot"
                    If i + 1 < args.Length Then screenshotPath = args(i + 1)
                    i += 1
            End Select
            i += 1
        End While

        If selfTestDir IsNot Nothing Then
            Return SelfTestRunner.Run(selfTestDir)
        End If

        Application.SetHighDpiMode(HighDpiMode.SystemAware)
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        AddHandler Application.ThreadException,
            Sub(sender, e) HandleCrash(e.Exception)
        AddHandler AppDomain.CurrentDomain.UnhandledException,
            Sub(sender, e) HandleCrash(TryCast(e.ExceptionObject, Exception))

        If screenshotPath IsNot Nothing Then
            Using form As New MainForm()
                form.LoadDemo()
                form.Show()
                Application.DoEvents()
                Using bmp As New Bitmap(form.Width, form.Height)
                    form.DrawToBitmap(bmp, New Rectangle(0, 0, form.Width, form.Height))
                    bmp.Save(screenshotPath, ImageFormat.Png)
                End Using
                form.Close()
            End Using
            Return 0
        End If

        Application.Run(New MainForm())
        Return 0
    End Function

    Private Sub HandleCrash(ex As Exception)
        If ex Is Nothing Then Return
        Dim logPath = Diagnostics.SaveCrashLog(ex)
        MessageBox.Show(
            $"予期しないエラーが発生しました。{vbLf}{ex.Message}{vbLf}{vbLf}" &
            $"クラッシュログ: {If(String.IsNullOrEmpty(logPath), "(保存できませんでした)", logPath)}",
            "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error)
    End Sub
End Module

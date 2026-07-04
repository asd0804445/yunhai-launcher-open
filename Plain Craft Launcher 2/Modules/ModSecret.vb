'由於包含加解密等安全資訊，本檔案中的部分程式碼已被刪除

Friend Module ModSecret

    '標註 PCL 的不同分支，僅用於替換標記
    Public Const VersionBranchMain As String = "雲海紀元"
    '在開源版的登錄檔與常規版的登錄檔隔離，以防資料衝突
    Public Const RegFolder As String = "PCLDebug"
    '用於微軟登入的 ClientId
    '用於微軟登入的 ClientId
    '雲海紀元:依序取用 環境變數 PCL_MS_CLIENT_ID → 執行檔旁的 client_id.txt → 空字串
    '註冊 Azure 應用程式取得 client_id 後,將它貼進執行檔同資料夾的 client_id.txt 即可啟用正版登入(免重編)
    Public ReadOnly Property OAuthClientId As String
        Get
            Dim Env = Environment.GetEnvironmentVariable("PCL_MS_CLIENT_ID")
            If Not String.IsNullOrWhiteSpace(Env) Then Return Env.Trim()
            Try
                Dim FilePath = PathExeFolder & "client_id.txt"
                If IO.File.Exists(FilePath) Then
                    Dim Content = IO.File.ReadAllText(FilePath).Trim()
                    If Not String.IsNullOrWhiteSpace(Content) Then Return Content
                End If
            Catch
            End Try
            '雲海紀元:內建 client_id(仍可用環境變數或 client_id.txt 覆寫)
            Return ""
        End Get
    End Property
    'CurseForge API Key
    Public CurseForgeAPIKey As String = If(Environment.GetEnvironmentVariable("PCL_CURSEFORGE_API_KEY"), "")
    '用於匿名資料收集的騰訊雲日誌服務上報 URL，形如 https://{region}.cls.tencentcs.com/track?topic_id={topic_id}
    Public Const ClsBaseUrl As String = ""

#Region "網路鑑權"

    Friend Function SecretCdnSign(UrlWithMark As String) As String
        If Not UrlWithMark.EndsWithF("{CDN}") Then Return UrlWithMark
        Return UrlWithMark.Replace("{CDN}", "").Replace(" ", "%20")
    End Function
    ''' <summary>
    ''' 設定 Headers 的 UA、Referer。
    ''' </summary>
    Friend Sub SecretHeadersSign(Url As String, ByRef Req As HttpRequestMessage, Optional SimulateBrowserHeaders As Boolean = False)
        If Not Req.Headers.UserAgent.Any Then
            If Url.Contains("baidupcs.com") OrElse Url.Contains("baidu.com") Then
                Req.Headers.Add("User-Agent", "LogStatistic")  '#4951
            ElseIf SimulateBrowserHeaders Then
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)} Mozilla/5.0 AppleWebKit/537.36 Chrome/63.0.3239.132 Safari/537.36")
            Else
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)}")
            End If
        End If
        If Not SimulateBrowserHeaders Then Req.Headers.Add("Referer", $"http://{VersionCode}.open.pcl2.server/")
        If Url.Contains("api.curseforge.com") Then Req.Headers.Add("x-api-key", CurseForgeAPIKey)
    End Sub

#End Region

#Region "主題"

    Public Color1 As New MyColor(52, 61, 74)
    Public Color2 As New MyColor(11, 91, 203)
    Public Color3 As New MyColor(19, 112, 243)
    Public Color4 As New MyColor(72, 144, 245)
    Public Color5 As New MyColor(150, 192, 249)
    Public Color6 As New MyColor(213, 230, 253)
    Public Color7 As New MyColor(222, 236, 253)
    Public Color8 As New MyColor(234, 242, 254)
    Public ColorBg0 As New MyColor(150, 192, 249)
    Public ColorBg1 As New MyColor(190, Color7)
    Public ColorGray1 As New MyColor(64, 64, 64)
    Public ColorGray2 As New MyColor(115, 115, 115)
    Public ColorGray3 As New MyColor(140, 140, 140)
    Public ColorGray4 As New MyColor(166, 166, 166)
    Public ColorGray5 As New MyColor(204, 204, 204)
    Public ColorGray6 As New MyColor(235, 235, 235)
    Public ColorGray7 As New MyColor(240, 240, 240)
    Public ColorGray8 As New MyColor(245, 245, 245)
    Public ColorSemiTransparent As New MyColor(1, Color8)

    Public ThemeNow As Integer = -1
    Public ColorHue As Integer = 210, ColorSat As Integer = 85, ColorLightAdjust As Integer = 0, ColorHueTopbarDelta As OneOf(Of Integer, Integer()) = 0
    Public ThemeDontClick As Integer = 0

    Public Sub ThemeRefresh(Optional NewTheme As Integer = -1)
        Try
            If ThemeNow = NewTheme AndAlso NewTheme >= 0 Then Return
            If NewTheme >= 0 Then ThemeNow = NewTheme

            Color1 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.2, 25 + ColorLightAdjust * 0.3)
            Color2 = New MyColor().FromHSL2(ColorHue, ColorSat, 45 + ColorLightAdjust)
            Color3 = New MyColor().FromHSL2(ColorHue, ColorSat, 55 + ColorLightAdjust)
            Color4 = New MyColor().FromHSL2(ColorHue, ColorSat, 65 + ColorLightAdjust)
            Color5 = New MyColor().FromHSL2(ColorHue, ColorSat, 80 + ColorLightAdjust * 0.4)
            Color6 = New MyColor().FromHSL2(ColorHue, ColorSat, 91 + ColorLightAdjust * 0.1)
            Color7 = New MyColor().FromHSL2(ColorHue, ColorSat, 95)
            Color8 = New MyColor().FromHSL2(ColorHue, ColorSat, 97)
            ColorBg0 = Color4 * 0.4 + Color5 * 0.4 + ColorGray4 * 0.2
            ColorBg1 = New MyColor(190, Color7)

            ColorSemiTransparent = New MyColor(1, Color8)
            Application.Current.Resources("ColorBrush1") = New SolidColorBrush(Color1)
            Application.Current.Resources("ColorBrush2") = New SolidColorBrush(Color2)
            Application.Current.Resources("ColorBrush3") = New SolidColorBrush(Color3)
            Application.Current.Resources("ColorBrush4") = New SolidColorBrush(Color4)
            Application.Current.Resources("ColorBrush5") = New SolidColorBrush(Color5)
            Application.Current.Resources("ColorBrush6") = New SolidColorBrush(Color6)
            Application.Current.Resources("ColorBrush7") = New SolidColorBrush(Color7)
            Application.Current.Resources("ColorBrush8") = New SolidColorBrush(Color8)
            Application.Current.Resources("ColorBrushBg0") = New SolidColorBrush(ColorBg0)
            Application.Current.Resources("ColorBrushBg1") = New SolidColorBrush(ColorBg1)
            Application.Current.Resources("ColorObject1") = CType(Color1, Color)
            Application.Current.Resources("ColorObject2") = CType(Color2, Color)
            Application.Current.Resources("ColorObject3") = CType(Color3, Color)
            Application.Current.Resources("ColorObject4") = CType(Color4, Color)
            Application.Current.Resources("ColorObject5") = CType(Color5, Color)
            Application.Current.Resources("ColorObject6") = CType(Color6, Color)
            Application.Current.Resources("ColorObject7") = CType(Color7, Color)
            Application.Current.Resources("ColorObject8") = CType(Color8, Color)
            Application.Current.Resources("ColorObjectBg0") = CType(ColorBg0, Color)
            Application.Current.Resources("ColorObjectBg1") = CType(ColorBg1, Color)
            ThemeRefreshMain()
        Catch ex As Exception
            Logger.Error(ex, "重新整理主題顏色失敗", LogBehavior.Toast)
        End Try
    End Sub
    Public Sub ThemeRefreshMain()
        RunInUi(
        Sub()
            If Not FrmMain.IsLoaded Then Return
            '頂部條背景
            Dim Brush = New LinearGradientBrush With {.EndPoint = New Point(1, 0), .StartPoint = New Point(0, 0)}
            Dim Deltas = ColorHueTopbarDelta.Switch(Function(d) New Integer() {-d, 0, d}, Function(d) d)
            Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(ColorHue + Deltas(0), ColorSat, 48 + ColorLightAdjust)})
            Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(ColorHue + Deltas(1), ColorSat, 54 + ColorLightAdjust)})
            Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(ColorHue + Deltas(2), ColorSat, 48 + ColorLightAdjust)})
            FrmMain.PanTitle.Background = Brush
            FrmMain.PanTitle.Background.Freeze()
            '主頁面背景
            If Settings.Get(Of Boolean)("UiBackgroundColorful") Then
                Brush = New LinearGradientBrush With {.EndPoint = New Point(0.1, 1), .StartPoint = New Point(0.9, 0)}
                Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(ColorHue - 15, ColorSat * 0.8, 91)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, 91)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(ColorHue + 15, ColorSat * 0.8, 91)})
                FrmMain.PanForm.Background = Brush
            Else
                FrmMain.PanForm.Background = New MyColor(245, 245, 245)
            End If
            FrmMain.PanForm.Background.Freeze()
        End Sub)
    End Sub
    ''' <summary>
    ''' 雲海紀元：依目前選定的啟動器主題設定色相／飽和度等參數，再重新整理主題色。
    ''' 取代原始碼中被移除的主題色對應邏輯，使 15 個主題與自定義滑桿皆可正常套用。
    ''' </summary>
    Public Sub ApplyLauncherTheme()
        Dim Id As Integer = Settings.Get(Of Integer)("UiLauncherTheme")
        ColorLightAdjust = 0
        ColorHueTopbarDelta = 0
        Select Case Id
            Case 0 '龍貓藍
                ColorHue = 210 : ColorSat = 85
            Case 1 '甜檸青
                ColorHue = 165 : ColorSat = 70
            Case 2 '小草綠
                ColorHue = 115 : ColorSat = 60
            Case 3 '菠蘿黃
                ColorHue = 45 : ColorSat = 85
            Case 4 '橡木棕
                ColorHue = 28 : ColorSat = 55
            Case 5 '玄素黑
                ColorHue = 210 : ColorSat = 6 : ColorLightAdjust = -14
            Case 6 '鐵桿粉
                ColorHue = 330 : ColorSat = 70
            Case 7 '神秘紫
                ColorHue = 270 : ColorSat = 60
            Case 8 '秋儀金
                ColorHue = 40 : ColorSat = 80
            Case 9 '活躍橙
                ColorHue = 25 : ColorSat = 90
            Case 10 '跳票紅
                ColorHue = 0 : ColorSat = 80
            Case 11 '極客藍
                ColorHue = 218 : ColorSat = 90 : ColorLightAdjust = -3
            Case 12 '滑稽彩
                ColorHue = 285 : ColorSat = 90
            Case 13 '歐皇彩
                ColorHue = 45 : ColorSat = 95
            Case 14 '自定義
                ColorHue = Settings.Get(Of Integer)("UiLauncherHue")
                ColorSat = Settings.Get(Of Integer)("UiLauncherSat")
                ColorLightAdjust = Settings.Get(Of Integer)("UiLauncherLight")
                ColorHueTopbarDelta = Settings.Get(Of Integer)("UiLauncherDelta")
            Case Else
                ColorHue = 210 : ColorSat = 85
        End Select
        ThemeNow = -1 '強制重新整理，繞過「同主題早退」判斷
        ThemeRefresh(Id)
    End Sub
    Friend Sub ThemeCheckAll(EffectSetup As Boolean)
        '雲海紀元：套用目前主題色
        ApplyLauncherTheme()
    End Sub
    Friend Function ThemeCheckOne(Id As Integer) As Boolean
        Return True
    End Function
    Friend Function ThemeUnlock(Id As Integer, Optional ShowDoubleHint As Boolean = True, Optional UnlockHint As String = Nothing) As Boolean
        Return False
    End Function

#End Region

#Region "更新"

    ''' <summary>
    ''' 雲海紀元：啟動器更新資訊來源(update.json)網址。
    ''' 依序取用 環境變數 PCL_UPDATE_URL → 執行檔旁的 update_url.txt → 內建預設。
    ''' 這樣日後更換發布位置免重編。
    ''' </summary>
    Public ReadOnly Property UpdateManifestUrl As String
        Get
            Dim Env = Environment.GetEnvironmentVariable("PCL_UPDATE_URL")
            If Not String.IsNullOrWhiteSpace(Env) Then Return Env.Trim()
            Try
                Dim FilePath = PathExeFolder & "update_url.txt"
                If IO.File.Exists(FilePath) Then
                    Dim Content = IO.File.ReadAllText(FilePath).Trim()
                    If Not String.IsNullOrWhiteSpace(Content) Then Return Content
                End If
            Catch
            End Try
            Return ""
        End Get
    End Property

    ''' <summary>雲海紀元：下載完成待重啟套用的新版 exe 路徑(啟動時會被清理)。</summary>
    Private ReadOnly Property UpdateNewExePath As String
        Get
            Return PathExeFolder & "PCL\Plain Craft Launcher 2.exe"
        End Get
    End Property

    ''' <summary>「檢查更新」按鈕：手動檢查，一定回報結果(含「已是最新版」)。</summary>
    Friend Sub UpdateCheckByButton()
        RunInNewThread(Sub() UpdateCheck(True), "雲海紀元手動檢查更新", ThreadPriority.Normal)
    End Sub

    ''' <summary>
    ''' 雲海紀元：檢查遠端 update.json，比對版本後依「更新模式」設定決定自動下載或提示。
    ''' IsManual=True 為手動點按(一定回報)，False 為啟動時背景自動檢查。
    ''' </summary>
    Friend Sub UpdateCheck(IsManual As Boolean)
        Try
            '讀取遠端更新資訊
            Dim Raw As String = NetRequestByClient(UpdateManifestUrl, Timeout:=If(IsManual, 15000, 10000), RequireJson:=True, MakeLog:=IsManual)
            Dim Json As JObject = GetJson(Raw)
            Dim RemoteCode As Integer = Json("versionCode").ToObject(Of Integer)
            Dim RemoteName As String = If(Json("versionName") IsNot Nothing, Json("versionName").ToString, $"v{RemoteCode}")
            Dim DownloadUrl As String = If(Json("url") IsNot Nothing, Json("url").ToString, "")
            Dim Sha As String = If(Json("sha256") IsNot Nothing, Json("sha256").ToString.Trim(), "")
            Dim Mandatory As Boolean = Json("mandatory") IsNot Nothing AndAlso Json("mandatory").ToObject(Of Boolean)
            Dim Notice As String = If(Json("notice") IsNot Nothing, Json("notice").ToString, "")
            '比對版本
            If RemoteCode <= VersionCode Then
                If IsManual Then Hint($"目前已是最新版本(雲海紀元 v{VersionYunhai})！", HintType.Green)
                Return
            End If
            If String.IsNullOrWhiteSpace(DownloadUrl) Then
                If IsManual Then Hint("發現新版本，但更新資訊缺少下載網址。", HintType.Red)
                Return
            End If
            '依「更新模式」設定過濾(僅背景自動檢查時)：0 自動下載 / 1 提示 / 2 僅重大 / 3 關閉
            Dim Mode As Integer = Settings.Get(Of Integer)("SystemSystemUpdate")
            If Not IsManual Then
                If Mode = 3 Then Return
                If Mode = 2 AndAlso Not Mandatory Then Return
            End If
            '偵測到新版本 → 更新前一律先詢問「是否現在更新」(不再靜默下載)
            Dim NoticeLine As String = If(Notice = "", "", vbCrLf & vbCrLf & Notice)
            If MyMsgBox($"偵測到新版本 {RemoteName}！{NoticeLine}{vbCrLf}{vbCrLf}是否現在更新？", "偵測到新版本",
                        "現在更新", "稍後再說") <> 1 Then
                If IsManual Then Hint("你可以稍後在「設定 → 系統 → 檢查更新」再進行更新。", HintType.Blue)
                Return
            End If
            UpdateDownloadAndApply(DownloadUrl, Sha, RemoteName, Notice, IsManual)
        Catch ex As ThreadInterruptedException
            Throw
        Catch ex As Exception
            Logger.Warn(ex, "檢查更新失敗")
            If IsManual Then Hint("檢查更新失敗：" & ex.Message, HintType.Red)
        End Try
    End Sub

    ''' <summary>雲海紀元：下載新版 exe(附 SHA256 校驗)，成功後提示重啟套用。</summary>
    Private Sub UpdateDownloadAndApply(DownloadUrl As String, Sha As String, RemoteName As String, Notice As String, IsManual As Boolean)
        Try
            If IsManual Then Hint($"正在下載更新 {RemoteName}……", HintType.Blue)
            FileUtils.Delete(UpdateNewExePath)
            '下載並校驗 SHA256(FileChecker 依 64 字元自動判別為 SHA256)
            Dim Check As FileChecker = If(String.IsNullOrWhiteSpace(Sha), Nothing, New FileChecker(Hash:=Sha, CanUseExistsFile:=False))
            NetDownloadByLoader(DownloadUrl, UpdateNewExePath, Check:=Check)
            IsUpdateWaitingRestart = True
            Logger.Info($"雲海紀元更新已下載完成：{RemoteName}")
            Dim NoticeLine As String = If(Notice = "", "", vbCrLf & Notice)
            '已在背景執行緒；MyMsgBox 自行封送 UI，直接呼叫即可(勿再包 RunInUi 以免 UI 執行緒自阻塞)
            If MyMsgBox($"{RemoteName} 已下載完成！{NoticeLine}{vbCrLf}{vbCrLf}是否立即重啟以套用更新？", "更新就緒",
                        "立即重啟", "稍後重啟") = 1 Then
                UpdateRestart(True)
            Else
                Hint("更新將在下次關閉啟動器時自動套用。", HintType.Blue)
            End If
        Catch ex As ThreadInterruptedException
            IsUpdateWaitingRestart = False
            FileUtils.Delete(UpdateNewExePath)
            Throw
        Catch ex As Exception
            IsUpdateWaitingRestart = False
            FileUtils.Delete(UpdateNewExePath)
            Logger.Warn(ex, "下載更新失敗")
            If IsManual Then Hint("下載更新失敗：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Friend IsUpdateWaitingRestart As Boolean = False

    ''' <summary>
    ''' 雲海紀元：在舊程序端啟動「替換程序」——拉起下載好的新 exe 並帶 --update 引數，
    ''' 由新 exe 等舊程序退出後覆蓋原檔。TriggerRestart=True 時覆蓋後會重新開啟啟動器。
    ''' </summary>
    Public Sub UpdateRestart(TriggerRestart As Boolean)
        Try
            Dim NewExe As String = UpdateNewExePath
            If Not FileUtils.Exists(NewExe) Then Return
            Dim OldExe As String = PathExe
            Dim MyPid As Integer = Process.GetCurrentProcess().Id
            Dim Args As String = $"--update {MyPid} ""{OldExe}"" ""{NewExe}"" {If(TriggerRestart, "true", "false")}"
            Dim P As New Process()
            P.StartInfo.FileName = NewExe
            P.StartInfo.Arguments = Args
            P.StartInfo.UseShellExecute = True
            P.StartInfo.WorkingDirectory = PathExeFolder
            P.Start()
            Logger.Info($"雲海紀元：已啟動更新替換程序(重啟={TriggerRestart})")
            If TriggerRestart Then FormMain.EndProgramForce(ProcessReturnValues.TaskDone)
        Catch ex As Exception
            Logger.Error(ex, "啟動更新替換程序失敗", LogBehavior.Toast)
        End Try
    End Sub

    ''' <summary>
    ''' 雲海紀元：在「新 exe」端執行(由 --update 引數觸發)。等舊程序退出→覆蓋原檔→視需要重啟。
    ''' 此函式在 Application 早期即被呼叫，執行後整個程序會退出。
    ''' </summary>
    Public Sub UpdateReplace(ProcessId As Integer, OldFileName As String, NewFileName As String, TriggerRestart As Boolean)
        Try
            '等待舊程序退出(最多 15 秒)
            Try
                Dim OldProc = Process.GetProcessById(ProcessId)
                OldProc.WaitForExit(15000)
            Catch
                '舊程序可能已退出或找不到，忽略
            End Try
            Threading.Thread.Sleep(500)
            '覆蓋原檔(檔案短暫被鎖時重試)
            Dim Success As Boolean = False
            For i As Integer = 1 To 20
                Try
                    IO.File.Copy(NewFileName, OldFileName, True)
                    Success = True
                    Exit For
                Catch
                    Threading.Thread.Sleep(500)
                End Try
            Next
            '覆蓋成功且要求重啟 → 開啟更新後的啟動器
            If Success AndAlso TriggerRestart Then
                Dim P As New Process()
                P.StartInfo.FileName = OldFileName
                P.StartInfo.UseShellExecute = True
                P.StartInfo.WorkingDirectory = IO.Path.GetDirectoryName(OldFileName)
                P.Start()
            End If
        Catch
            '替換程序中無法可靠記錄日誌，靜默處理
        End Try
    End Sub

    ''' <summary>
    ''' 確保 PathTemp/Latest.exe 是最新正式版的 PCL，它會被用於整合包打包。
    ''' 如果不是，則下載一個。
    ''' </summary>
    Friend Sub DownloadLatestPCL(Optional LoaderToSyncProgress As LoaderBase = Nothing)
        '注意：如果要自行實現這個功能，請換用另一個檔案路徑，以免與官方版本衝突
    End Sub

#End Region

#Region "聯網配置"

    ''' <summary>
    ''' 聯網獲取的配置資訊。
    ''' 若獲取失敗或仍在獲取中，可能為 Nothing。
    ''' </summary>
    Public ServerConfig As JObject

    Public ServerLoader As New LoaderTask(Of Integer, Integer)("PCL 配置更新", Sub() Logger.Info("該版本中不包含更新通知功能……"), Priority:=ThreadPriority.BelowNormal) With
        {.ReloadTimeout = 1000 * 60 * 60} '超時 1 小時

#End Region

#Region "贊助等級"

    Public ReadOnly Property CurrentRank As DonationRank
        Get
            Return DonationRank.None
        End Get
    End Property

    Public Sub InputPotatoCode(IsUpdating As Boolean)
    End Sub
    Friend Sub GeneratePotatoCode()
    End Sub

    ''' <summary>
    ''' 獲取裝置識別碼。
    ''' </summary>
    Friend Function GetIdentify() As String
        Return "0000-0000-0000-0000"
    End Function

#End Region

End Module

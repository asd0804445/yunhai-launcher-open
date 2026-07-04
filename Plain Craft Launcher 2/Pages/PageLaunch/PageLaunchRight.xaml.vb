Imports System.Windows.Threading

Public Class PageLaunchRight
    Implements IRefreshable, IDispatcherUnhandledException

    Private Sub Init() Handles Me.Loaded
        PanBack.ScrollToHome()
        PanLog.Visibility = ModeDebug.ToVisibility
        '快照版提示
        PanHint.Visibility =
            (BuildType <> BuildTypes.Release AndAlso VersionBranchMain = "Official" AndAlso
             CurrentRank < DonationRank.Rank23 AndAlso Not Settings.Get(Of Boolean)("HintSnapshot")).ToVisibility
    End Sub

#Region "主頁"

    ''' <summary>
    ''' 重新整理主頁。
    ''' </summary>
    Private Sub Refresh() Handles Me.Loaded
        RunInThread(
        Sub()
            Try
                SyncLock RefreshLock
                    RefreshReal()
                End SyncLock
            Catch ex As Exception
                Logger.Error(ex, "載入 PCL 主頁自定義資訊失敗", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
            End Try
        End Sub)
    End Sub
    Private Sub RefreshReal()
        Dim Content As String = Nothing, Url As String = Nothing
        Select Case Settings.Get(Of Integer)("UiCustomType")
            Case 1
                '載入本地檔案
                Logger.Info("主頁自定義資料來源：本地檔案")
                Content = FileUtils.TryReadAsString(PathExeFolder & "PCL\Custom.xaml")
            Case 2
                '聯網下載
                Url = Settings.Get(Of String)("UiCustomNet")
            Case 3
                '預設
                Select Case Settings.Get(Of Integer)("UiCustomPreset")
                    Case 0
                        Logger.Info("主頁預設：你知道嗎")
                        Content = "
                            <local:MyCard Title=""你知道嗎？"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{hint}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""重新整理主頁"" EventData=""/""
                                    Logo=""M875.52 148.48C783.36 56.32 655.36 0 512 0 291.84 0 107.52 138.24 30.72 332.8l122.88 46.08C204.8 230.4 348.16 128 512 128c107.52 0 199.68 40.96 271.36 112.64L640 384h384V0L875.52 148.48zM512 896c-107.52 0-199.68-40.96-271.36-112.64L384 640H0v384l148.48-148.48C240.64 967.68 368.64 1024 512 1024c220.16 0 404.48-138.24 481.28-332.8L870.4 645.12C819.2 793.6 675.84 896 512 896z"" />
                            </local:MyCard>"
                    Case 1
                        Logger.Info("主頁預設：回聲洞")
                        Content = "
                            <local:MyCard Title=""回聲洞"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{cave}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""重新整理主頁"" EventData=""/""
                                    Logo=""M875.52 148.48C783.36 56.32 655.36 0 512 0 291.84 0 107.52 138.24 30.72 332.8l122.88 46.08C204.8 230.4 348.16 128 512 128c107.52 0 199.68 40.96 271.36 112.64L640 384h384V0L875.52 148.48zM512 896c-107.52 0-199.68-40.96-271.36-112.64L384 640H0v384l148.48-148.48C240.64 967.68 368.64 1024 512 1024c220.16 0 404.48-138.24 481.28-332.8L870.4 645.12C819.2 793.6 675.84 896 512 896z"" />
                            </local:MyCard>"
                    Case 2
                        Logger.Info("主頁預設：Minecraft 新聞")
                        Url = "https://mcnews.meloong.com"
                    Case 3
                        Logger.Info("主頁預設：簡單主頁")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/MFn233/Custom.xaml"
                    Case 4
                        Logger.Info("主頁預設：每日整合包推薦")
                        Url = "https://pclsub.sodamc.com/"
                    Case 5
                        Logger.Info("主頁預設：Minecraft 皮膚推薦")
                        Url = "https://forgepixel.com/pcl_sub_file"
                    Case 6
                        Logger.Info("主頁預設：OpenBMCLAPI 儀表盤 Lite")
                        Url = "https://pcl-bmcl.milu.ink/"
                    Case 7
                        Logger.Info("主頁預設：主頁市場")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/p/Homepages/Homepage.Market/Custom.xaml"
                    Case 8
                        Logger.Info("主頁預設：更新日誌")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/Joker2184/UpdateHomepage.xaml"
                    Case 9
                        Logger.Info("主頁預設：PCL 新功能說明書")
                        Url = "https://raw.gitcode.com/WForst-Breeze/WhatsNewPCL/raw/main/Custom.xaml"
                    Case 10
                        Logger.Info("主頁預設：OpenMCIM Dashboard")
                        Url = "https://files.mcimirror.top/PCL"
                    Case 11
                        Logger.Info("主頁預設：雜誌主頁")
                        Url = "http://118.195.192.193:26995/d/magazine-homepage-pcl/Custom.xaml"
                    Case 12
                        Logger.Info("主頁預設：PCL GitHub 儀表盤")
                        Url = "https://ddf.pcl-community.top/Custom.xaml"
                    Case 13
                        Logger.Info("主頁預設：PCL 更新摘要")
                        Url = "https://raw.gitcode.com/ENC_Euphony/PCL-AI-Summary-HomePage/raw/master/Custom.xaml"
                    Case 14
                        Logger.Info("主頁預設：今日新聞熱點")
                        Url = "https://pcl.wyc-w.top/index.xaml"
                    Case 15
                        Logger.Info("主頁預設：Minecraft 芝士站")
                        Url = "https://www.xxag.top/mkss"
                    Case 16
                        Logger.Info("主頁預設：整合包推薦引擎")
                        Url = "https://qawsedrftgyhujiko.fun/pcl2/Custom.xaml"
                End Select
        End Select
        '聯網下載
        If Not String.IsNullOrWhiteSpace(Url) Then
            If Url = Settings.Get(Of String)("CacheSavedPageUrl") AndAlso FileUtils.Exists(PathTemp & "Cache\Custom.xaml") Then
                '快取可用
                Logger.Info("主頁自定義資料來源：聯網快取檔案")
                Content = FileUtils.TryReadAsString(PathTemp & "Cache\Custom.xaml")
                '後臺更新快取
                OnlineLoader.Start((Url, False))
            Else
                '快取不可用
                Logger.Info("主頁自定義資料來源：聯網全新下載")
                Hint("正在載入主頁……")
                RunInUiWait(Sub() LoadContent(Nothing)) '在載入結束前清空頁面
                Settings.Set("CacheSavedPageVersion", "")
                OnlineLoader.Start((Url, True)) '下載完成後將會再次觸發更新
                Return
            End If
        End If
        '同步到 UI
        RunInUi(Sub() LoadContent(Content))
    End Sub
    Private RefreshLock As New Object

    '聯網獲取主頁檔案
    Private OnlineLoader As New LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer)("下載主頁", AddressOf OnlineLoaderSub) With {.ReloadTimeout = 10 * 60 * 1000}
    Private Sub OnlineLoaderSub(Task As LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer))
        Dim Address As String = Task.Input.Address '#3721 中連續觸發兩次導致內容變化
        Dim ShouldRefresh As Boolean = Task.Input.ShouldRefresh
        Try
            '替換自定義變數與設定
            Address = ArgumentReplace(Address, AddressOf WebUtility.HtmlEncode)
            '獲取版本校驗地址
            Dim VersionAddress As String
            If Address.Contains(".xaml") Then
                VersionAddress = Address.Replace(".xaml", ".xaml.ini")
            Else
                VersionAddress = Address.BeforeFirst("?")
                If Not VersionAddress.EndsWithF("/") Then VersionAddress += "/"
                VersionAddress += "version"
                If Address.Contains("?") Then VersionAddress += "?" & Address.AfterFirst("?")
            End If
            '校驗版本
            Dim Version As String = ""
            Try
                Version = NetRequestByClientRetry(VersionAddress)
                If Version.Length > 1000 Then Throw New Exception($"獲取的主頁版本過長（{Version.Length} 字元）")
                Dim CurrentVersion As String = Settings.Get(Of String)("CacheSavedPageVersion")
                If Version <> "" AndAlso CurrentVersion <> "" AndAlso Version = CurrentVersion Then
                    Logger.Info($"當前快取的主頁已為最新，當前版本：{Version}，檢查源：{VersionAddress}")
                    Return
                End If
                Logger.Info($"需要下載聯網主頁，當前版本：{Version}，檢查源：{VersionAddress}")
            Catch exx As Exception
                Logger.Warn(exx, $"聯網獲取主頁版本失敗")
                Logger.Info($"無法檢查聯網主頁版本，將直接下載，檢查源：{VersionAddress}")
            End Try
            '實際下載
            Dim FileContent As String = NetRequestByClientRetry(Address)
            Logger.Info($"已聯網下載主頁，內容長度：{FileContent.Length}，來源：{Address}")
            Settings.Set("CacheSavedPageUrl", Address)
            Settings.Set("CacheSavedPageVersion", Version)
            FileUtils.Write(PathTemp & "Cache\Custom.xaml", FileContent)
            '若內容變更則要求重新整理
            If LoadedContentHash <> FileContent.GetStableHashCode() AndAlso ShouldRefresh Then Refresh()
        Catch ex As Exception
            Logger.Error(ex, $"下載主頁失敗（{Address}）", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
        End Try
    End Sub

    ''' <summary>
    ''' 立即強制重新整理主頁。
    ''' 必須在 UI 執行緒呼叫。
    ''' </summary>
    Public Sub ForceRefresh() Implements IRefreshable.Refresh
        Logger.Info("要求強制重新整理主頁")
        ClearCache()
        '實際的重新整理
        If FrmMain.PageCurrent.Page = FormMain.PageType.Launch Then
            PanBack.ScrollToHome()
            Refresh()
        Else
            FrmMain.PageChange(FormMain.PageType.Launch)
        End If
    End Sub

    ''' <summary>
    ''' 清空主頁快取資訊。
    ''' </summary>
    Private Sub ClearCache()
        LoadedContentHash = Nothing
        OnlineLoader.Input = ("", True)
        Settings.Set("CacheSavedPageUrl", "")
        Settings.Set("CacheSavedPageVersion", "")
        Logger.Info("已清空主頁快取")
    End Sub

    ''' <summary>
    ''' 從文本內容中載入主頁。
    ''' 必須在 UI 執行緒呼叫。
    ''' </summary>
    Private Sub LoadContent(Content As String)
        Try
            SyncLock LoadContentLock
                '如果載入目標內容一致則不載入
                Dim Hash = If(Content, "").GetStableHashCode()
                If Hash = LoadedContentHash Then Return
                LoadedContentHash = Hash
                '實際載入內容
                PanCustom.Children.Clear()
                If String.IsNullOrWhiteSpace(Content) Then
                    Logger.Info($"例項化：清空主頁 UI，來源為空")
                    Return
                End If
                Dim LoadStartTime As Date = Date.Now
                '修改時應同時修改 PageOtherHelpDetail.Init
                Content = ArgumentReplace(Content, AddressOf EscapeUtils.XmlEscape)
                Do While Content.Contains("xmlns")
                    Content = Content.RegexReplace("xmlns[^""']*(""|')[^""']*(""|')", "").Replace("xmlns", "") '禁止宣告名稱空間
                Loop
                Content = "<StackPanel xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:sys=""clr-namespace:System;assembly=mscorlib"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" xmlns:local=""clr-namespace:PCL;assembly=Plain Craft Launcher 2"" xmlns:core=""clr-namespace:MeloongCore;assembly=MeloongCore"" xmlns:corewpf=""clr-namespace:MeloongCore.Wpf;assembly=MeloongCore.Wpf"">" & Content & "</StackPanel>"
                Logger.Info($"例項化：載入主頁 UI 開始，最終內容長度：{Content.Count}")
                PanCustom.Children.Add(GetObjectFromXML(Content))
                '載入計時
                Dim LoadCostTime = (Date.Now - LoadStartTime).Milliseconds
                Logger.Info($"例項化：載入主頁 UI 完成，耗時 {LoadCostTime}ms")
                If LoadCostTime > 3000 Then Hint($"主頁載入過於緩慢（花費了 {Math.Round(LoadCostTime / 1000, 1)} 秒），請向主頁作者反饋此問題，或暫時停止使用該主頁")
            End SyncLock
        Catch ex As Exception
            Logger.Warn(ex, $"載入失敗的主頁內容：{vbCrLf}{Content}")
            OnLoadContentFailed(ex)
        End Try
    End Sub
    ''' <summary>
    ''' 載入主頁失敗時呼叫。
    ''' </summary>
    Private Sub OnLoadContentFailed(ex As Exception)
        If ModeDebug OrElse Settings.Get(Of Integer)("UiCustomType") = 1 Then
            Logger.Warn(ex, "載入主頁失敗")
            If MyMsgBox(If(TypeOf ex Is UnauthorizedAccessException, ex.Message, $"主頁內容編寫有誤，請根據下列錯誤資訊進行檢查：{vbCrLf}{ex.GetDisplay(False)}"),
                        "載入主頁失敗", "重試", "取消") = 1 Then ForceRefresh()
        Else
            Logger.Error(ex, "載入主頁失敗", LogBehavior.Toast)
        End If
    End Sub
    ''' <summary>
    ''' 捕獲主頁在 Measure 和 Arrange 階段丟擲的異常。
    ''' </summary>
    Private Sub DispatcherUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs) Implements IDispatcherUnhandledException.DispatcherUnhandledException
        If TypeOf e.Exception IsNot Markup.XamlParseException Then Return
        e.Handled = True
        LoadContent(Nothing)
        OnLoadContentFailed(e.Exception)
    End Sub

    Private LoadedContentHash As ULong? = Nothing
    Private LoadContentLock As New Object

#End Region

End Class

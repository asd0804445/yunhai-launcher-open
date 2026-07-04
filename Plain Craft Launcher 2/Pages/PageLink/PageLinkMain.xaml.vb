Imports System.Globalization
Imports System.Net.Sockets

Public Class PageLinkMain
    Private Const INVITE_CODE_VERSION As Integer = 2

    '===============================
    '  狀態機與前端頁面
    '===============================

#Region "狀態管理"

    Public Enum LinkStates
        Waiting
        Loading
        Failed
        Finished
    End Enum
    Public Shared LinkState As LinkStates = LinkStates.Waiting

    ''' <summary>
    ''' 切換到指定的狀態。
    ''' </summary>
    Private Sub ChangeState(NewState As LinkStates)
        If LinkState = NewState Then Return
        Dim OldState = LinkState
        LinkState = NewState
        Logger.Info($"主狀態由 {OldState} 變更為 {NewState}")
        '觸發狀態切換
        RunInUi(
        Sub()
            Select Case NewState
                Case LinkStates.Waiting
                    SwitchToWaiting(OldState)
                Case LinkStates.Loading
                    SwitchToLoading(OldState)
                Case LinkStates.Failed
                    SwitchToFailed(OldState)
                Case LinkStates.Finished
                    SwitchToFinished(OldState)
            End Select
        End Sub)
    End Sub

    '讓載入器的 成功/失敗 事件觸發狀態切換
    Private Sub LoaderInit() Handles Me.Initialized
        PageLoaderInit(Load, PanLoad, PanContent, PanAlways, LinkLoader, AutoRun:=False)
        AddHandler LinkLoader.OnStateChangedUi,
        Sub(Loader As LoaderBase, NewState As LoadState, OldState As LoadState)
            Select Case NewState
                Case LoadState.Finished
                    ChangeState(LinkStates.Finished)
                Case LoadState.Failed
                    Telemetry("聯機失敗", "Exception", FilterUserName(Loader.Error.GetDisplay(True), "*"))
                    ChangeState(LinkStates.Failed)
            End Select
        End Sub
    End Sub

    '頁面動畫相容
    Private Sub UpdatePanelVisibility() Handles Me.PageEnter
        FrmLinkMain.PanSelect.Visibility = If(LinkState = LinkStates.Waiting, Visibility.Visible, Visibility.Collapsed)
        FrmLinkMain.PanFinish.Visibility = If(LinkState = LinkStates.Finished, Visibility.Visible, Visibility.Collapsed)
    End Sub

#End Region

#Region "初始頁面 (Waiting)"

    '由任意狀態切換到 Waiting
    Private Sub SwitchToWaiting(OldState As LinkStates)
        '載入器與程序狀態
        LinkLoader.Interrupt()
        SyncLock LinkLoader.LockState
            LinkLoader.State = LoadState.Waiting
        End SyncLock
        ProcessStop()
        '頁面切換
        If OldState <> LinkStates.Finished Then
            '從完成頁面退出時，PageOnContentExit 結束會觸發 PageEnter 事件，這會呼叫 UpdatePanelVisibility
            '如果在現在提前呼叫了，會丟失完成頁面的退出動畫
            UpdatePanelVisibility()
        End If
        PageOnContentExit()
    End Sub

    '===============================
    '  頁面 UI
    '===============================

    '建立
    Private Sub Create_MouseLeftButtonUp() Handles PanSelectCreate.MouseLeftButtonUp
        '輸入埠號
        Dim Port As String = MyMsgBoxInput("輸入埠", $"在單人遊戲的暫停選單選擇 {vbLQ}對區域網開放{vbRQ}，然後輸入埠數字。{vbCrLf}甚至可以輸入其他遊戲的埠……嗯……",
            ValidateRules:=New ObjectModel.Collection(Of Validate) From {New ValidateInteger(1024, 65535)},
            HintText:="埠號")
        If Port Is Nothing Then Return
        '基礎資訊
        IsServerSide = True
        ServerPort = Port
        Dim GenerateRandomCode =
        Function() As String
            Dim Result As String = ""
            For i = 1 To 5
                Result &= RandomInteger(0, 35).ConvertRadix(36)
            Next
            Return Result.Replace("O", "0").Replace("I", "1")
        End Function
        NetworkName = $"P{ServerPort.ConvertRadix(16).PadLeft(4, "0"c)}-{GenerateRandomCode()}"
        NetworkSecret = GenerateRandomCode()
        DiscoverNodeID = -1
        Logger.Info($"嘗試建立房間，網路名 {NetworkName}，網路密碼 {NetworkSecret}，埠 {ServerPort}")
        '啟動
        ChangeState(LinkStates.Loading)
    End Sub

    '加入
    Private Shared LastCode As String = Nothing
    ''' <summary>
    ''' 輸入邀請碼，切換到聯機頁並立即加入房間。
    ''' </summary>
    Public Shared Sub Join() Handles PanSelectJoin.MouseLeftButtonUp
        Dim Code As String = MyMsgBoxInput("輸入邀請碼", "輸入房主發給你的邀請碼。",
            HintText:=If(String.IsNullOrEmpty(LastCode), "", "使用上一次的邀請碼"))
        If Not String.IsNullOrEmpty(LastCode) AndAlso Code IsNot Nothing AndAlso Code = "" Then Code = LastCode
        If Code Is Nothing Then Return
        Join(Code)
    End Sub
    Public Sub JoinInternal(Code As String)
        If Code Is Nothing Then Return
        '基礎格式校驗
        Dim ValidateResult = ValidateCodeFormat(Code)
        If ValidateResult IsNot Nothing Then
            Hint(ValidateResult, HintType.Red)
            Return
        End If
        Code = FixCodeFormat(Code)
        Logger.Info($"實際使用的邀請碼：{Code}")
        '基礎資訊
        IsServerSide = False
        ServerPort = Code.Substring(1, 4).Upper.ConvertRadix(16, 10)
        NetworkName = Code.Substring(0, 11)
        NetworkSecret = Code.Substring(12, 5)
        If Code.Substring(20, 3) = "000" Then
            DiscoverNodeID = -2
        Else
            DiscoverNodeID = Code.Substring(20, 3).Upper.ConvertRadix(16, 10)
        End If
        Logger.Info($"嘗試加入房間，網路名 {NetworkName}，網路密碼 {NetworkSecret}，埠 {ServerPort}，發現節點 {DiscoverNodeID}")
        '啟動
        LastCode = Code
        ChangeState(LinkStates.Loading)
    End Sub
    Public Shared Function ValidateCodeFormat(Code As String) As String
        If Code Is Nothing Then Return "邀請碼為空！"
        Code = FixCodeFormat(Code)
        '判斷型別
        If Not (Code.Length >= 14 AndAlso Code(0) = "P"c AndAlso Code(5) = "-"c AndAlso Code(11) = "-"c) Then
            If Code.StartsWithF("U/") Then 'HMCL
                Return "請讓房主使用 PCL 建立房間！"
            ElseIf Code.Length = 10 Then 'PCL CE
                Return "請讓房主使用非社群版的 PCL 建立房間！"
            Else
                Return "邀請碼有誤，請讓房主使用 PCL 建立房間！"
            End If
        End If
        '校驗版本
        If Code.Length >= 23 AndAlso Code(17) = "-"c AndAlso
            Val(Code.Substring(18, 2)) > INVITE_CODE_VERSION Then Return "你的 PCL 版本太老了，請在更新 PCL 之後再聯機！"
        Return Nothing
    End Function
    Private Shared Function FixCodeFormat(Code As String) As String
        Code = Code.Between("【", "】").Between("[", "]") '從完整訊息中提取
        Code = Code.Upper.Replace("O", "0").Replace("I", "1") '輸入修正
        '版本 1 相容
        If Code.Length >= 17 AndAlso (Code.Length < 23 OrElse (Code.Length >= 18 AndAlso Code(17) <> "-"c)) Then
            Code = Code.Substring(0, 17) & "-0105E"
        End If
        Return Code
    End Function

    '自動加入

    ''' <summary>
    ''' 切換到聯機頁並立即加入指定房間。
    ''' </summary>
    Public Shared Sub Join(Code As String)
        If LinkState <> LinkStates.Waiting Then
            Hint("你已經在聯機房間中了！", HintType.Red)
        ElseIf FrmMain.PageCurrent = FormMain.PageType.Link Then
            FrmLinkMain.JoinInternal(Code)
        Else
            AutoJoinCode = Code
            FrmMain.PageChange(FormMain.PageType.Link, FormMain.PageSubType.LinkMain)
        End If
    End Sub
    '在進入頁面時自動嘗試加入房間
    Private Shared AutoJoinCode As String = Nothing
    Private Sub PanSelectJoin_Loaded() Handles PanSelectJoin.Loaded
        If AutoJoinCode Is Nothing Then Return
        If LinkState = LinkStates.Waiting Then JoinInternal(AutoJoinCode)
        AutoJoinCode = Nothing
    End Sub

#End Region

#Region "載入頁面 (Loading | Failed)"

    '由 Waiting 或 Failed 狀態切換到 Loading
    Private Sub SwitchToLoading(OldState As LinkStates)
        '清理變數
        Peers = Nothing
        FailCount = 0
        '載入器與程序狀態
        LinkLoader.Start(IsForceRestart:=True)
        '頁面切換會由 Loader 呼叫 MyPageRight 來觸發
        'UI 更新
        UpdateProgressBar(0)
        LabLoadTitle.Text = If(IsServerSide, "建立房間中", "加入房間中")
        UpdateLoadingPage("正在初始化……", "準備初始化")
    End Sub

    '由 Loading 狀態切換到 Failed
    Private Sub SwitchToFailed(OldState As LinkStates)
        '載入器與程序狀態
        LinkLoader.Interrupt()
        ProcessStop()
        'UI 更新
        UpdateProgressBar(1)
        '顯示錯誤資訊
        LabLoadTitle.Text = FailReason
        Dim Brief As String = LinkLoader.Error.GetDisplay(False)
        Dim InnerEx As Exception = LinkLoader.Error
        If InnerEx.Message.StartsWithF("$") Then Brief = InnerEx.Message
        Do Until InnerEx.InnerException Is Nothing
            InnerEx = InnerEx.InnerException
            If InnerEx.Message.StartsWithF("$") Then Brief = InnerEx.Message
        Loop
        LabLoadDesc.Text = If(Brief.StartsWithF("$"), Brief.TrimStart("$"), LinkLoader.Error.GetDisplay(True))
        Logger.Warn(LinkLoader.Error, LabLoadTitle.Text)
    End Sub

    '===============================
    '  頁面 UI
    '===============================

    Private Sub UpdateLoadingPage(Title As String, FailBrief As String)
        If FailReason = FailBrief & "失敗" Then Return
        FailReason = FailBrief & "失敗"
        Logger.Info($"開始步驟：{Title}")
        RunInUiWait(
        Sub()
            If FrmLinkMain Is Nothing OrElse Not FrmLinkMain.LabLoadDesc.IsLoaded Then Return
            FrmLinkMain.LabLoadDesc.Text = Title
        End Sub)
    End Sub
    Private FailReason As String = "準備初始化"

    '取消載入
    Private Sub BtnLoadCancel_Click() Handles BtnLoadCancel.Click
        ChangeState(LinkStates.Waiting)
    End Sub

    '點選重試
    Private Sub CardLoad_MouseLeftButtonUp() Handles CardLoad.MouseLeftButtonUp
        ChangeState(LinkStates.Loading)
    End Sub

    '進度條
    Private Sub UpdateProgressBar(Optional Value As Double = -1)
        If Value = -1 Then Value = LinkLoader.Progress
        Dim DisplayingProgress As Double = ColumnProgressA.Width.Value
        If Math.Round(Value - DisplayingProgress, 3) = 0 Then Return
        If DisplayingProgress <= Value Then
            Dim NewProgress As Double = If(Value = 1, 1, DisplayingProgress +
                (Value - DisplayingProgress) ^ 2 * 0.5)
            AniStart({
                AaGridLengthWidth(ColumnProgressA, NewProgress - ColumnProgressA.Width.Value, 200),
                AaGridLengthWidth(ColumnProgressB, (1 - NewProgress) - ColumnProgressB.Width.Value, 200)
            }, "Link Progress")
        Else
            ColumnProgressA.Width = New GridLength(Value, GridUnitType.Star)
            ColumnProgressB.Width = New GridLength(1 - Value, GridUnitType.Star)
            AniStop("Link Progress")
        End If
    End Sub
    Private Sub CardLoad_SizeChanged() Handles CardLoad.SizeChanged
        RectProgressClip.Rect = New Rect(0, 0, CardLoad.ActualWidth, 12)
    End Sub

#End Region

#Region "完成頁面 (Finished)"

    '由 Loading 狀態切換到 Finished
    Private Sub SwitchToFinished(OldState As LinkStates)
        '由於只可能從載入器的完成事件觸發，不需要管載入器
        UpdatePanelVisibility() '頁面的實際切換會由 Loader 呼叫 MyPageRight 來觸發

        'UI 更新
        If IsServerSide Then
            LabFinishTitle.Text = "已建立房間"
            LabFinishDesc.Text = $"把邀請碼發給朋友，讓大家加入房間吧！{vbCrLf}邀請碼：{GetInviteCode()}"
            BtnFinishExit.Text = "關閉"
            BtnFinishPing.ToolTip = "網路延遲"
            BtnFinishCopy.Visibility = Visibility.Visible
            Copy() '立即複製邀請碼
            '下邊欄
            BtnFinishPort.Visibility = Visibility.Visible
            LabFinishPort.Visibility = Visibility.Visible
            BtnFinishIp.Visibility = Visibility.Collapsed
            LabFinishIp.Visibility = Visibility.Collapsed
            LabFinishPort.Text = ServerPort
        Else
            LabFinishTitle.Text = "已加入房間"
            LabFinishDesc.Text = $"在多人遊戲頁面的最下方就能找到聯機房間！{vbCrLf}注意：使用離線登入時不要手動輸入 IP！"
            BtnFinishExit.Text = "離開"
            BtnFinishPing.ToolTip = "與房主的延遲"
            BtnFinishCopy.Visibility = Visibility.Collapsed
            '下邊欄
            BtnFinishPort.Visibility = Visibility.Collapsed
            LabFinishPort.Visibility = Visibility.Collapsed
            LabFinishIp.Text = ClientAddress
            BtnFinishIp.Visibility = Visibility.Visible
            LabFinishIp.Visibility = Visibility.Visible
        End If
        Update() '立即重新整理
    End Sub

    '===============================
    '  頁面 UI
    '===============================

    '退出
    Private Sub BtnFinishExit_Click() Handles BtnFinishExit.Click
        TryExit(False, False)
    End Sub
    ''' <summary>
    ''' 退出聯機。
    ''' 返回是否彈出了警告視窗並且玩家選擇了取消。
    ''' </summary>
    Public Function TryExit(Silent As Boolean, Closing As Boolean) As Boolean
        If LinkState = LinkStates.Waiting OrElse LinkState = LinkStates.Failed Then Return False
        If Not Silent Then
            If IsServerSide AndAlso PeopleCount > 1 Then
                If MyMsgBox("你確定要關閉聯機房間嗎？" & vbCrLf & "所有玩家都需要重新輸入邀請碼才可加入遊戲！", "退出聯機", "確定", "取消", IsWarn:=True) = 2 Then Return True
            ElseIf Closing Then
                If MyMsgBox(If(IsServerSide, "你確定要關閉聯機房間嗎？", "你確定要離開聯機房間嗎？"), "退出聯機", "確定", "取消") = 2 Then Return True
            End If
        End If
        ChangeState(LinkStates.Waiting)
        Return False
    End Function

    '複製邀請碼
    Private Sub Copy() Handles BtnFinishCopy.Click
        Dim CodeText As String = $"在 PCL 啟動器中輸入邀請碼【{GetInviteCode()}】，即可加入聯機房間！"
        ClipboardSet(CodeText, False)
        Settings.Set("LinkLastAutoJoinInviteCode", CodeText)
        Hint("已複製邀請碼！", HintType.Green)
    End Sub
    Private Function GetInviteCode() As String
        Return $"{NetworkName}-{NetworkSecret}-{INVITE_CODE_VERSION.ToString.PadLeft(2, "0"c)}{ _
            If(DiscoverNodeID = -1, 0, DiscoverNodeID).ConvertRadix(16).PadLeft(3, "0"c)}"
    End Function

    '複製 IP
    Private Sub BtnFinishIp_MouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs) Handles BtnFinishIp.MouseLeftButtonUp
        ClipboardSet(ClientAddress, False)
        Hint("已複製伺服器地址！", HintType.Green)
    End Sub

#End Region

    '===============================
    '  後端
    '===============================

    ''' <summary>
    ''' EasyTier 所在的資料夾路徑，以 \ 結尾。
    ''' </summary>
    Private PathEasyTier As String = PathAppdata & "EasyTier\"
    ''' <summary>
    ''' 當前是服務端還是客戶端。
    ''' </summary>
    Private IsServerSide As Boolean
    ''' <summary>
    ''' 服務端對映前的埠號。
    ''' </summary>
    Private ServerPort As Integer
    ''' <summary>
    ''' 客戶端對映後的埠號。
    ''' </summary>
    Private ClientPort As Integer
    ''' <summary>
    ''' RPC 埠號。
    ''' </summary>
    Private RPCPort As Integer
    ''' <summary>
    ''' 在客戶端對映後的地址。
    ''' 除非已作為客戶端啟動 EasyTier，否則一直為 Nothing。
    ''' </summary>
    Private ClientAddress As String = Nothing
    ''' <summary>
    ''' 發現節點的 ID。
    ''' 若必須設定自定義節點則為 -2；若等待選擇則為 -1；選擇回退節點則為 0；否則為對應節點的 ID。
    ''' </summary>
    Private DiscoverNodeID As Integer = -1
    ''' <summary>
    ''' 網路資訊。
    ''' </summary>
    Private NetworkName As String, NetworkSecret As String

#Region "載入"

    Private WithEvents LinkLoader As New LoaderCombo(Of Integer)("聯機", {
        New LoaderTask(Of Integer, Integer)("獲取配置", AddressOf InitConfig) With {.ProgressWeight = 8},
        New LoaderTask(Of Integer, List(Of NetFile))("準備下載聯機模組", AddressOf InitPrepareDownload) With {.ProgressWeight = 2},
        New LoaderDownload("下載聯機模組", New List(Of NetFile)) With {.ProgressWeight = 40},
        New LoaderTask(Of Integer, Integer)("啟動聯機模組", AddressOf InitLaunch) With {.ProgressWeight = 50}
    })

    '1. 獲取伺服器配置
    Private Sub InitConfig(Task As LoaderTask(Of Integer, Integer))
        UpdateLoadingPage("正在聯網獲取配置……", "聯網獲取配置")
        If VersionBranchMain <> "Official" Then
            Throw New Exception($"$開源版無法聯網獲取配置。{vbCrLf}你可以在 PCL 官方版的快取資料夾下檢視 ServerConfig 的當前內容， 並在程式碼中進行相應修改。")
        End If
        ServerLoader.WaitForExit(LoaderToSyncProgress:=Task)
        If ServerConfig Is Nothing Then Throw New Exception("無法從伺服器獲取配置")
        '檢查是否已停用聯機功能
        Dim DisableReason = ServerConfig("Link")?("DisableReason2")?.ToString
        If Not String.IsNullOrEmpty(DisableReason) Then Throw New Exception("$" & DisableReason) 'TODO: 可能不會顯示錯誤原因？
        If CType(ServerConfig("Link"), JObject).ContainsKey("MinVersionCode") AndAlso
           VersionCode < ServerConfig("Link")("MinVersionCode").ToObject(Of Integer) Then
            Throw New Exception("$你的 PCL 版本太老了，請在更新 PCL 之後再聯機！")
        End If
    End Sub

    '2. 獲取需要下載的檔案
    Private ServerVersion As Integer
    Private Sub InitPrepareDownload(Task As LoaderTask(Of Integer, List(Of NetFile)))
        '獲取 CPU 架構
        UpdateLoadingPage("正在獲取 CPU 架構……", "獲取 CPU 架構")
        Dim Architecture As String = GetType(String).Assembly.GetName().ProcessorArchitecture
        Select Case Architecture
            Case Reflection.ProcessorArchitecture.X86
                Architecture = "i686"
            Case Reflection.ProcessorArchitecture.Amd64
                Architecture = "x86_64"
            Case Reflection.ProcessorArchitecture.Arm
                Architecture = "arm64"
            Case Else
                Logger.Warn($"CPU 是不支援的 {Architecture} 架構，這可能會導致聯機模組無法啟動！")
                Architecture = "arm64"
        End Select
        Logger.Info($"CPU 架構：{Architecture}")
        Telemetry("聯機開始")
        '檢查 EasyTier 版本
        UpdateLoadingPage("正在檢查聯機模組版本……", "檢查聯機模組版本")
        If Not (FileUtils.Exists(PathEasyTier & "聯機模組 CLI.exe") AndAlso FileUtils.Exists(PathEasyTier & "聯機模組.exe") AndAlso
                FileUtils.Exists(PathEasyTier & "Packet.dll")) Then
            Settings.Set("LinkEasyTierVersion", -1)
        End If
        Dim LocalVersion As Integer = Settings.Get(Of Integer)("LinkEasyTierVersion")
        ServerVersion = ServerConfig("Link")("EasyTierVersion")
        Dim RequiredFiles As New List(Of NetFile)
        Logger.Info($"EasyTier 本地版本：{LocalVersion}，需求版本：{ServerVersion}")
        If LocalVersion < ServerVersion Then
            RequiredFiles.Add(New NetFile(
                ServerConfig("Link")("Downloads").Select(Function(UrlEntry) UrlEntry.ToString.Replace("{arch}", Architecture)),
                PathEasyTier & "EasyTier.zip",
                New FileChecker(MinSize:=1024 * 1024 * 2)))
        End If
        '開始下載
        UpdateLoadingPage("正在下載聯機模組……", "下載聯機模組")
        Task.Output = RequiredFiles
    End Sub

    '3. 啟動聯機模組
    Private Sub InitLaunch(Task As LoaderTask(Of Integer, Integer))
        '解壓檔案
        UpdateLoadingPage("正在解壓聯機模組……", "解壓聯機模組")
        If FileUtils.Exists(PathEasyTier & "EasyTier.zip") Then
            '解壓
            Dim ExtractPath As String = RequestTaskTempFolder()
            FileUtils.ExtractToDirectory(PathEasyTier & "EasyTier.zip", ExtractPath,
                progressHandler:=Sub(Percentage) Task.Progress = Percentage * 0.05)
            DirectoryUtils.Copy(DirectoryUtils.GetDirectories(ExtractPath).First, PathEasyTier)
            '重新命名
            FileUtils.Delete(PathEasyTier & "聯機模組.exe")
            FileUtils.Move(PathEasyTier & "easytier-core.exe", PathEasyTier & "聯機模組.exe")
            FileUtils.Delete(PathEasyTier & "聯機模組 CLI.exe")
            FileUtils.Move(PathEasyTier & "easytier-cli.exe", PathEasyTier & "聯機模組 CLI.exe")
            '清理
            FileUtils.Delete(PathEasyTier & "EasyTier.zip")
            Settings.Set("LinkEasyTierVersion", ServerVersion)
        End If
        Task.Progress = 0.07
        '獲取節點列表
        UpdateLoadingPage("正在獲取節點列表……", "獲取節點列表")
        Dim RawPeers As List(Of String)
        Dim CustomPeers As String = Settings.Get(Of String)("LinkCustomPeer")
        If String.IsNullOrWhiteSpace(CustomPeers) Then
            If DiscoverNodeID = -2 AndAlso Not IsServerSide Then
                Panic("未填寫自定義節點設定", $"$你必須在 {vbLQ}自定義節點{vbRQ} 設定中填寫與房主相同的內容，{vbCrLf}才能進入該房間！")
                Return
            End If
            RawPeers = GetTargetPeers()
        Else
            If DiscoverNodeID <> -2 AndAlso Not IsServerSide Then Hint("房主可能沒有使用自定義節點設定，請確認你們的自定義節點設定是否一致！")
            RawPeers = CustomPeers.Split("，,".ToCharArray).Select(Function(p) p.Trim).Where(Function(p) Not String.IsNullOrEmpty(p)).ToList()
            Logger.Info($"使用自定義節點：{CustomPeers}")
        End If
        Task.Progress = 0.13
        '獲取空閒埠
        UpdateLoadingPage("正在啟動聯機模組……", "啟動聯機模組")
        Dim FreePorts = FindFreePorts(5, ServerPort)
        ClientPort = FreePorts(0)
        RPCPort = FreePorts(1)
        Dim ListenersPort As Integer = FreePorts(2) '它會佔用【當前、當前 +1、當前 +2】共三個埠
        '獲取啟動引數
        Dim Arguments As String = ServerConfig("Link")("Argument")
        Arguments += $" --network-name={NetworkName} --network-secret={NetworkSecret} --listeners {ListenersPort} --rpc-portal {RPCPort} --private-mode true"
        Dim HostName = If(IsServerSide, "Server-", "Client-") & Identify.GetStableHashCode().ConvertRadix(36).TrimStart("-"c).EnsureLength("0", 6)
        If IsServerSide Then
            Arguments += $" -i 10.114.114.114 --hostname={HostName} --tcp-whitelist={ServerPort} --udp-whitelist={ServerPort}"
        Else
            Arguments += $" -d --hostname={HostName} --tcp-whitelist=0 --udp-whitelist=0"
            '埠轉發
            ClientAddress = $"localhost:{ClientPort}"
            Arguments += $" --port-forward tcp://[{IPAddress.IPv6Loopback}]:{ClientPort}/10.114.114.114:{ServerPort}"
            Arguments += $" --port-forward udp://[{IPAddress.IPv6Loopback}]:{ClientPort}/10.114.114.114:{ServerPort}"
            Arguments += $" --port-forward tcp://{IPAddress.Loopback}:{ClientPort}/10.114.114.114:{ServerPort}"
            Arguments += $" --port-forward udp://{IPAddress.Loopback}:{ClientPort}/10.114.114.114:{ServerPort}"
        End If
        For Each Peer As String In RawPeers
            Arguments += $" -p=""{Peer}"""
        Next
        If Settings.Get(Of Integer)("LinkLatencyMode") = 1 Then Arguments += " --latency-first"
        '啟動程序
        ProcessStart(Arguments)
        Task.Progress = 0.15
        '等待連線
        Dim TimeoutCounter As Integer = 0
        Do
            Thread.Sleep(500) '為避免還沒啟動好先跑 CLI 了，先等半秒
            '重新整理資訊
            CheckCrash()
            RefreshPeerLoader.WaitForExit(IsForceRestart:=True)
            '查詢目標節點
            Dim Ping = GetPeerPing()
            If Ping > 0 Then
                Logger.Info($"已與目標建立連線，當前 Ping 為 {Ping:0.0}ms")
                Telemetry("聯機成功", "Server", IsServerSide, "NAT", NATType)
                Exit Do '退出迴圈
            End If
            '更新進度
            Dim LastProgress = Task.Progress
            Dim PeerCount As Integer = If(Peers Is Nothing, -1, Peers.Where(Function(p) p.Ping > 0).Count)
            Select Case PeerCount
                Case -1 'CLI 無返回
                    Task.Progress = (Task.Progress + 0.02).Clamp(0.15, 0.25)
                Case 0 'CLI 有返回，但未連線到任何節點
                    UpdateLoadingPage("正在連線到節點……", "連線節點")
                    Task.Progress = (Task.Progress + 0.02).Clamp(If(IsServerSide, 0.5, 0.3), If(IsServerSide, 0.95, 0.5))
                Case Else '已連線到節點，但未連線到房主
                    UpdateLoadingPage("正在連線到房主……", "連線房主")
                    Task.Progress = (Task.Progress + 0.02).Clamp(Math.Min(0.45 + PeerCount * 0.05, 0.65), 0.95)
            End Select
            '超時判定
            If LastProgress <> Task.Progress Then
                TimeoutCounter = 0
            ElseIf TimeoutCounter < 30 * 2 Then
                TimeoutCounter += 1
            Else '進度停滯超過 30s
                Select Case PeerCount
                    Case -1 'CLI 無返回
                        Panic("無法啟動聯機模組", "近期日誌：" & vbCrLf & LogHistory.Join(vbCrLf))
                    Case 0 'CLI 有返回，但未連線到任何節點
                        Panic("無法連線到節點", $"請檢查你的網路環境是否良好。")
                    Case Else '已連線到節點，但未連線到房主
                        Panic("無法連線到房主", $"可能的原因：{vbCrLf}- 你或者房主的網路環境不佳{vbCrLf}- 房主已關閉房間{vbCrLf}- 邀請碼輸錯了")
                End Select
            End If
        Loop Until Task.IsInterrupted
        If Task.IsInterrupted Then Throw New ThreadInterruptedException
        '等待連線穩定，最多 5s
        If IsServerSide Then Return
        UpdateLoadingPage("連線最佳化中……", "最佳化連線")
        Task.Progress = 0.999
        For i = 1 To 50
            Dim Server = GetTargetPeer()
            If Server IsNot Nothing AndAlso Not Server.Relay AndAlso Server.Ping < 100 Then Return '結束
            If Task.IsInterrupted Then Throw New ThreadInterruptedException
            Thread.Sleep(100)
        Next
    End Sub
    ''' <summary>
    ''' 從線上配置和 API 獲取需要連線的節點列表，並更新發現節點 ID。
    ''' 根據發現節點 ID，會有以下行為變化：
    '''   -1：作為房主，根據負載均衡選擇一個發現節點。
    '''   0：作為加入者，但邀請碼未提供發現節點 ID，使用回退發現節點。
    '''   >0：作為加入者，根據 ID 選擇對應的發現節點；如果沒有，使用回退發現節點。
    ''' </summary>
    Private Function GetTargetPeers() As List(Of String)
        Dim FinalPeers As New List(Of String), FinalDiscoverID As Integer = -1
        Dim FallbackDiscoverID = ServerConfig("Link")("DiscoverPeerId").ToObject(Of Integer)
        Dim FallbackDiscoverAddress As String = ServerConfig("Link")("DiscoverPeer").ToString()
        Try
            '從 API 獲取節點列表
            Dim RawNodes As JObject
            Dim IsFallbackRawList As Boolean = False
            Try
                RawNodes = GetJson(NetRequestByClient("https://uptime.easytier.cn/api/nodes?page=1&per_page=1000", RequireJson:=True))
            Catch exx As Exception
                Logger.Warn(exx, "從源站獲取節點列表失敗，將使用 CDN 快取")
                RawNodes = GetJson(NetRequestByClientRetry("https://easytier.meloong.com/?page=1&per_page=1000", RequireJson:=True))
                IsFallbackRawList = True
            End Try
            '分析節點列表
            Dim Nodes As New List(Of JObject) '負載會新增在 load 欄位上
            Dim BlackList As List(Of String) = ServerConfig("Link")("PeersBlackList").Select(Function(p) p.ToString).ToList()
            For Each Node As JObject In RawNodes("data")("items")
                '狀態檢查
                Dim ID = Node("id").ToObject(Of Integer)
                If Not Node("is_active").ToObject(Of Boolean) OrElse Not Node("is_approved").ToObject(Of Boolean) Then Continue For
                If ID = DiscoverNodeID Then GoTo ForcedPass '若為指定的發現節點，忽略後續檢查
                If ID = FallbackDiscoverID Then Continue For '不主動選取回退發現節點
                If BlackList.Contains(Node("address").ToString) Then Continue For 'ServerConfig 黑名單
                If Node("usage_percentage").ToObject(Of Double) = 0 AndAlso RandomInteger(1, 100) <> 1 Then Continue For '或許節點有問題才導致是 0 負載，讓它只有 1% 機率被選中
                '標籤檢查
                Dim Tags = Node("tags").Select(Function(t) t.ToString).ToList
                If Not Tags.Contains("国内") OrElse Not Tags.Contains("MC中继") Then Continue For
                '計算負載並加入列表
ForcedPass:
                Dim Load As Double = Node("usage_percentage").ToObject(Of Double) '負載
                Load *= 110 - Node("health_percentage_24h").ToObject(Of Double) '可用率
                Node("load") = Load
                Nodes.Add(Node)
            Next
            '排序
            If Not IsFallbackRawList Then
                Nodes = Nodes.OrderBy(Function(n) n("load").ToObject(Of Double)).ToList() '按負載從低到高排序
            Else
                Nodes = Nodes.Shuffle().ToList() '回退到 CDN 快取時，由於負載資料可能過期，直接隨機選擇
            End If
            '選取發現節點
            Dim SelectedDiscoverNode As JObject = Nothing
            If DiscoverNodeID = -1 Then '-1：作為房主，根據負載均衡選擇一個發現節點
                SelectedDiscoverNode = Nodes.FirstOrDefault(Function(n) Not n("allow_relay").ToObject(Of Boolean))
            ElseIf DiscoverNodeID > 0 Then '>0：作為加入者，根據 ID 選擇對應的發現節點；如果沒有，使用回退發現節點
                SelectedDiscoverNode = Nodes.FirstOrDefault(Function(n) n("id").ToObject(Of Integer) = DiscoverNodeID)
                If SelectedDiscoverNode Is Nothing Then
                    Logger.Warn($"未找到 ID {DiscoverNodeID} 的發現節點")
                    Panic("房間已過期", "請讓房主重新建立房間！")
                    Throw New ThreadInterruptedException
                End If
            End If
            If SelectedDiscoverNode Is Nothing Then '使用回退發現節點
                SelectedDiscoverNode = New JObject From {{"address", FallbackDiscoverAddress}, {"id", FallbackDiscoverID}}
                Logger.Warn("將使用回退發現節點")
            End If
            FinalPeers.Add(SelectedDiscoverNode("address").ToString())
            FinalDiscoverID = SelectedDiscoverNode("id").ToObject(Of Integer)
            Logger.Info($"發現節點：{SelectedDiscoverNode("address")} (ID: {FinalDiscoverID})")
            '選取中繼節點
            If ModeDebug OrElse Not IsServerSide Then '房主只連線發現節點，不連線中繼節點
                Dim RelayCount As Integer = ServerConfig("Link")("RandomPeer").ToObject(Of Integer)
                Dim RelayNodes = Nodes.Where(Function(n) n("allow_relay").ToObject(Of Boolean)).ToList()
                If RelayNodes.Count < RelayCount Then Throw New Exception($"可用的中繼節點數量不足，需要 {RelayCount} 個，實際 {RelayNodes.Count} 個")
                FinalPeers.AddRange(RelayNodes.Take(RelayCount).Select(Function(n) n("address").ToString()))
            End If
        Catch ex As ThreadInterruptedException
            Throw
        Catch ex As Exception
            Logger.Error(ex, "獲取節點列表失敗，聯機質量可能受到影響", LogBehavior.Toast)
            FinalPeers.AddRange(ServerConfig("Link")("Peers").Select(Function(p) p.ToString))
            If FinalDiscoverID <= 0 Then
                FinalPeers.Add(FallbackDiscoverAddress)
                FinalDiscoverID = FallbackDiscoverID
            End If
        End Try
        '版本 1 相容
        If CType(ServerConfig("Link"), JObject).ContainsKey("EnableForcedPeer") Then
            FinalPeers.Add("tcp://mc1.easytier.cn:55558")
            If FinalDiscoverID <= 0 Then FinalDiscoverID = 94
        End If
        '強制新增的節點
        FinalPeers.AddRange(ServerConfig("Link")("MandatoryPeers").Select(Function(p) p.ToString))
        '結束
        DiscoverNodeID = FinalDiscoverID
        Return FinalPeers.Distinct.ToList
    End Function

#End Region

#Region "程序與日誌"

    ''' <summary>
    ''' EasyTier Core 程序。
    ''' </summary>
    Private Shared ProcessCore As Process
    Private Shared ProcessOutputHandle As AutoResetEvent, ProcessErrorHandle As AutoResetEvent

    ''' <summary>
    ''' 若程式正在執行，則結束程式程序。
    ''' 即使失敗也不會丟擲異常。
    ''' </summary>
    Public Shared Sub ProcessStop()
        Try
            '關閉未捕獲的程序
            For Each ProcessObject In Process.GetProcesses
                If ProcessObject.Id = ProcessCore?.Id Then Continue For
                If ProcessObject.ProcessName <> "聯機模組" AndAlso ProcessObject.ProcessName <> "聯機模組 CLI" Then Continue For
                Try
                    Logger.Info($"停止殘留的聯機模組，PID：{ProcessObject.Id}，程序名：{ProcessObject.ProcessName}")
                    ProcessObject.Kill()
                    ProcessObject.Close()
                Catch exx As Exception
                    Logger.Warn(exx, $"結束程序失敗（{ProcessObject.ProcessName}，PID {ProcessObject.Id}）")
                End Try
            Next
            '關閉由自身啟動的程序
            If ProcessCore IsNot Nothing AndAlso Not ProcessCore.HasExited Then
                Logger.Info($"停止所啟動的聯機模組，PID：{ProcessCore.Id}")
                ProcessCore.Kill()
                ProcessCore.Close()
                ProcessCore = Nothing
            End If
            '釋放資源
            ProcessOutputHandle?.Dispose()
            ProcessErrorHandle?.Dispose()
        Catch ex As Exception
            Logger.Warn(ex, "停止聯機模組失敗")
        End Try
    End Sub
    ''' <summary>
    ''' 出現意外錯誤，給出錯誤資訊並結束聯機。
    ''' </summary>
    Private Sub Panic(Brief As String, Detail As String)
        '常見原因分析
        If Detail.Contains("failed to listen on ") Then
            Detail = $"監聽埠失敗。{vbCrLf}請點選重試，如果還是出現此錯誤，可以重啟電腦解決。{vbCrLf}{vbCrLf}{Detail}"
        End If
        '顯示資訊
        If LinkState = LinkStates.Loading Then
            FailReason = Brief
            LinkLoader.Failed(New Exception(Detail))
        Else
            MyMsgBox(Detail, "聯機出錯：" & Brief, IsWarn:=True)
            ChangeState(LinkStates.Waiting)
            Telemetry("聯機失敗", "Exception", FilterUserName(Brief & "：" & Detail, "*"))
        End If
    End Sub

    ''' <summary>
    ''' 啟動程序。
    ''' </summary>
    Private Sub ProcessStart(Arguments As String)
        Dim Info = New ProcessStartInfo With {
            .FileName = PathEasyTier & "聯機模組.exe",
            .Arguments = Arguments,
            .UseShellExecute = False,
            .CreateNoWindow = True,
            .RedirectStandardError = True,
            .RedirectStandardOutput = True,
            .StandardOutputEncoding = Encoding.UTF8,
            .StandardErrorEncoding = Encoding.UTF8
        }
        Logger.Info($"正在啟動 EasyTier：{Arguments}")
        ProcessCore = New Process With {.StartInfo = Info}
        Dim LogLineHandler =
        Function(sender As Object, e As DataReceivedEventArgs, Handle As AutoResetEvent)
            Try
                If e.Data Is Nothing Then
                    Handle.[Set]()
                    Return Nothing
                End If
                ProcessLogLine(e.Data)
            Catch unused As ObjectDisposedException
            Catch ex As Exception
                Logger.Warn(ex, "讀取 EasyTier 資訊失敗")
            End Try
            Return Nothing
        End Function
        ProcessOutputHandle = New AutoResetEvent(False)
        AddHandler ProcessCore.OutputDataReceived, Function(sender, e) LogLineHandler(sender, e, ProcessOutputHandle)
        ProcessErrorHandle = New AutoResetEvent(False)
        AddHandler ProcessCore.ErrorDataReceived, Function(sender, e) LogLineHandler(sender, e, ProcessErrorHandle)
        ProcessCore.Start()
        ProcessCore.BeginOutputReadLine()
        ProcessCore.BeginErrorReadLine()
    End Sub
    Private Sub ProcessLogLine(Line As String)
        '記錄日誌
        Logger.Info(Line)
        LogHistory.Enqueue(Line)
        If LogHistory.Count >= 10 Then LogHistory.Dequeue()
        '檢查日誌內容
        If Line.ContainsIgnoreCase("new peer connection added") Then
            Logger.Warn($"已建立連線：{If(Line.RegexSeek("(?<=remote_addr.+?"")[^""}]{3,}"), Line)}")
            Update()
        ElseIf Line.ContainsIgnoreCase("peer connection removed") Then
            Logger.Warn($"已斷開連線：{If(Line.RegexSeek("(?<=remote_addr.+?"")[^""}]{3,}"), Line)}")
            Update()
        End If
    End Sub
    Private LogHistory As New Queue(Of String)(10)

#End Region

#Region "CLI 節點資訊獲取"

    Private Class Peer
        ''' <summary>
        ''' 該節點的型別。
        ''' </summary>
        Public ReadOnly Type As Types
        Public Enum Types
            ''' <summary>
            ''' 客戶端。
            ''' </summary>
            Client
            ''' <summary>
            ''' 伺服器。
            ''' </summary>
            Server
            ''' <summary>
            ''' 公共節點。
            ''' </summary>
            Misc
            ''' <summary>
            ''' 自己，或者自己的重複（它可能返回多個自己）。
            ''' </summary>
            Self
        End Enum
        ''' <summary>
        ''' 與該節點的延遲 (ms)。
        ''' 若是自己則為 0。
        ''' </summary>
        Public ReadOnly Ping As Double
        ''' <summary>
        ''' 名稱。
        ''' </summary>
        Public ReadOnly Name As String
        ''' <summary>
        ''' 是否通過中繼連線。
        ''' </summary>
        Public ReadOnly Relay As Boolean
        ''' <summary>
        ''' NAT 型別。
        ''' </summary>
        Public ReadOnly NATType As NATTypes

        ''' <summary>
        ''' 從 CLI 給出的資訊分析對應的資料。
        ''' </summary>
        Public Sub New(Info As JObject)
            '類別
            Dim PeerName = Info("hostname").ToString
            If Info("cost").ToString = "Local" Then
                Type = Types.Self
            ElseIf PeerName.StartsWithF("Client") Then
                Type = Types.Client
            ElseIf Info("ipv4") = "10.114.114.114" Then '只允許這個 IP 作為房主，避免網路被多個房主搞炸的情況
                Type = Types.Server
            Else
                Type = Types.Misc
            End If
            '基礎資訊
            Double.TryParse(Info("lat_ms"), NumberStyles.Any, CultureInfo.InvariantCulture, Ping)
            Name = PeerName
            Relay = Info("cost").ToString.ContainsIgnoreCase("relay")
            NATType = Info("nat_type").ToString.ToEnum(Of NATTypes)
        End Sub
        Public Overrides Function ToString() As String
            Return $"{Type} - {Name} - Ping {Ping:0.0}ms [中繼? {Relay}] - NAT {NATType}"
        End Function
    End Class
    Private Enum NATTypes
        'https://github.com/EasyTier/EasyTier/blob/6bb2fd9a15ab2499bdeabdcc3a925e9bd9aebf50/easytier/src/proto/common.proto#L129
        Unknown = 0
        OpenInternet = 1
        NoPAT = 2
        FullCone = 3
        Restricted = 4
        PortRestricted = 5
        Symmetric = 6
        SymUdpFirewall = 7
        SymmetricEasyInc = 8
        SymmetricEasyDec = 9
        ''' <summary>
        ''' 尚未獲取。
        ''' </summary>
        Pending = 10
    End Enum

    ''' <summary>
    ''' 當前的節點列表，使用 RefreshPeerLoader 來重新整理。
    ''' 若尚未成功獲取過則為 Nothing，但保證在載入完成後至少是一個列表。
    ''' </summary>
    Private Peers As List(Of Peer) = Nothing
    ''' <summary>
    ''' 自己的 NAT 型別。
    ''' </summary>
    Private NATType As NATTypes = NATTypes.Pending

    ''' <summary>
    ''' 呼叫 EasyTier CLI 獲取已連線節點資訊。
    ''' 這會過濾掉尚未完成連線的其他節點以及自己。
    ''' 若在載入完成後連續獲取失敗 3 次，則會強制斷開連線。
    ''' </summary>
    Private RefreshPeerLoader As New LoaderTask(Of Integer, List(Of Peer))("EasyTier CLI", AddressOf RefreshPeer)
    Private Sub RefreshPeer()
        Try
            Dim CliResult = StartProcessAndGetOutput(PathEasyTier & "聯機模組 CLI.exe", $"-o json -p 127.0.0.1:{RPCPort} peer", 2000, Encoding:=Encoding.UTF8, PrintLog:=False)
            '解析
            If Not CliResult.Contains("lat_ms") Then Throw New Exception("CLI 呼叫失敗：" & vbCrLf & CliResult)
            If GetUuid() Mod If(ModeDebug, 23, 103) = 0 Then Logger.Info($"CLI 輸出抽樣：{vbCrLf}{CliResult}")
            Dim NewPeers As New List(Of Peer)
            For Each Line As JObject In CType(GetJson(CliResult), JArray)
                Try
                    Dim Peer = New Peer(Line)
                    If Peer.Type = Peer.Types.Self Then
                        NATType = Peer.NATType '記錄自己的 NAT
                    Else
                        NewPeers.Add(Peer)
                    End If
                Catch exx As Exception
                    Logger.Warn(exx, $"錯誤的資訊（{Line}）")
                End Try
            Next
            '完成
            Peers = NewPeers
            FailCount = 0
        Catch ex As Exception
            Logger.Warn(ex, "獲取節點資訊失敗")
            If LinkState = LinkStates.Finished Then
                FailCount += 1
                If FailCount >= 4 Then Panic("獲取節點資訊失敗", ex.Message)
            End If
        End Try
    End Sub
    ''' <summary>
    ''' CLI 呼叫連續失敗的次數。
    ''' </summary>
    Private FailCount As Integer = 0

    ''' <summary>
    ''' 根據當前的節點列表獲取 Ping 值。
    ''' 服務端會返回所有節點中最低的 Ping，客戶端會返回服務端的 Ping。
    ''' 0 代表尚不可用。
    ''' </summary>
    Private Function GetPeerPing() As Double
        Dim Peer = GetTargetPeer()
        If Peer Is Nothing Then Return 0
        Return Peer.Ping
    End Function
    ''' <summary>
    ''' 服務端會返回所有節點中 Ping 大於 0 最低的那一個，客戶端會返回服務端。
    ''' 若沒有則為 Nothing。
    ''' </summary>
    Private Function GetTargetPeer() As Peer
        If Peers Is Nothing Then Return Nothing
        Dim Targets As IEnumerable(Of Peer)
        If IsServerSide Then
            Targets = Peers.Where(Function(p) p.Ping > 0)
        Else
            Targets = Peers.Where(Function(p) p.Type = Peer.Types.Server AndAlso p.Ping > 0)
        End If
        If Not Targets.Any Then Return Nothing
        '返回 Ping 且最低的那個
        Dim MinPing = Targets.Min(Function(p) p.Ping)
        Return Targets.First(Function(p) p.Ping = MinPing)
    End Function

    ''' <summary>
    ''' 獲取當前房間中的人數，包括自己。
    ''' 0 代表不可用。
    ''' </summary>
    Private ReadOnly Property PeopleCount As Integer
        Get
            If Peers Is Nothing Then Return 0
            Return Peers.Where(Function(p) p.Type <> Peer.Types.Misc).Count() + 1 '加上自己
        End Get
    End Property

#End Region

#Region "定時任務"

    '啟動
    Private Sub StartTimerThread() Handles Me.Loaded
        Static IsTimerStarted As Boolean = False
        If IsTimerStarted Then Return
        RunInNewThread(
        Sub()
            Dim Counter As Integer = 0
            Do While True
                Try
                    Thread.Sleep(200)
                    Counter += 200
                    '每秒執行一次
                    If Counter >= 1000 Then
                        Counter = 0
                        Update()
                    End If
                    '每 200ms 更新進度條
                    If LinkState = LinkStates.Loading Then RunInUi(AddressOf UpdateProgressBar)
                Catch ex As Exception
                    Logger.Error(ex, "聯機模組主時鐘出錯")
                    Thread.Sleep(10000)
                End Try
            Loop
        End Sub, "Link Timer")
    End Sub

    '每秒或進入頁面時觸發
    Private Sub Update() Handles Me.Loaded
        If LinkState <> LinkStates.Finished Then Return
        '重新獲取資訊
        SyncLock RefreshPeerLoader.LockState
            If RefreshPeerLoader.State <> LoadState.Loading Then RefreshPeerLoader.Start(IsForceRestart:=True)
        End SyncLock
        '更新 UI
        If FrmMain.PageCurrent = FormMain.PageType.Link Then
            RunInUi(
            Sub()
                'Logo 旋轉動畫
                AniStart(AaRotateTransform(ImgFinishLogo, 500, 5000), "Link Logo Rotation")
                'Ping
                Dim Ping As Double = GetPeerPing()
                Dim Connecting As Boolean = Ping Mod 500 = 0 OrElse $"{Ping:0.0}" = "1.0" OrElse FailCount > 0
                If Connecting Then
                    LabFinishPing.Text = "連線最佳化中"
                Else
                    LabFinishPing.Text = If(Ping >= 10, $"{Ping:0} ms", $"{Ping:0.0} ms")
                End If
                '人數顯示
                LabFinishPlayer.Text = PeopleCount & "  人"
                '------------------------
                '  提示條
                '------------------------
                HintFinish.Visibility = Visibility.Collapsed
                If IsServerSide Then Return '服務端沒有需要顯示的提示
                If Connecting Then Return '連線穩定過程中不顯示提示
                '中繼提示
                Dim Server As Peer = GetTargetPeer()
                If Server Is Nothing Then Return
                If Server.Relay Then
                    If NATType >= NATTypes.Symmetric AndAlso Server.NATType >= NATTypes.Symmetric Then
                        HintFinish.Text = "你和房主的網路環境都不太好，"
                    ElseIf NATType >= NATTypes.Symmetric Then
                        HintFinish.Text = "你的網路環境不太好，"
                    ElseIf Server.NATType >= NATTypes.Symmetric Then
                        HintFinish.Text = "房主的網路環境不太好，"
                    Else
                        HintFinish.Text = "你或者房主的網路環境不太好，"
                    End If
                    If String.IsNullOrWhiteSpace(Settings.Get(Of String)("LinkCustomPeer")) Then
                        HintFinish.Text &= "正使用社群節點進行中繼。"
                    Else
                        HintFinish.Text &= "正通過自定義節點進行中繼。"
                    End If
                    HintFinish.Visibility = Visibility.Visible
                    HintFinish.Theme = MyHint.Themes.Yellow
                    Return
                End If
                '環境比房主更好的提示
                If NATType >= NATTypes.PortRestricted Then Return '自身的 NAT 為 2 或更好
                If Server.NATType < NATTypes.PortRestricted Then Return '房主的 NAT 為 3 或更差
                Dim OtherPlayers = Peers.Where(Function(p) p.Type = Peer.Types.Client).ToList()
                If Not OtherPlayers.Any() Then Return '房間裡還有其他玩家
                If OtherPlayers.Any(Function(p) p.Relay) Then Return '自己可以與所有玩家打洞
                If OtherPlayers.All(Function(p) p.NATType < NATTypes.PortRestricted) Then Return '任意其他玩家的 NAT 為 3 或更差
                HintFinish.Visibility = Visibility.Visible
                HintFinish.Theme = MyHint.Themes.Blue
                HintFinish.Text = "你的網路環境比房主更好！如果你來當房主，其他玩家或許能更加流暢！"
            End Sub)
        End If
        '檢查核心狀態
        CheckCrash()
        '檢查節點狀態
        If Not Peers.Any Then
            Panic("網路連線已斷開", "請檢查你的網路環境是否正常。")
            Return
        End If
        If Not IsServerSide AndAlso Not Peers.Any(Function(p) p.Type = Peer.Types.Server) Then
            MyMsgBox("房主已離開房間！", "聯機結束")
            ChangeState(LinkStates.Waiting)
            Return
        End If
        '廣播聯機房間埠
        If Not IsServerSide Then
            Try
                Static BroadcastSocket As New Socket(SocketType.Dgram, ProtocolType.Udp)
                BroadcastSocket.SendTo(
                    Encoding.UTF8.GetBytes($"[MOTD]PCL 聯機房間[/MOTD][AD]{ClientPort}[/AD]"),
                    SocketFlags.None,
                    New IPEndPoint(IPAddress.Loopback, 4445))
            Catch ex As Exception
                Logger.Warn(ex, "廣播聯機房間埠失敗")
            End Try
        End If
    End Sub
    ''' <summary>
    ''' 檢查聯機模組是否崩潰。
    ''' </summary>
    Private Sub CheckCrash()
        If ProcessCore IsNot Nothing AndAlso Not ProcessCore.HasExited Then Return
        Panic("聯機模組已崩潰", "近期日誌：" & vbCrLf & LogHistory.Join(vbCrLf))
    End Sub

#End Region

End Class

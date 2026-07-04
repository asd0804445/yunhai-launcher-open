Public Class PageOtherLeft

    Private IsLoad As Boolean = False
    Private IsPageSwitched As Boolean = False '如果在 Loaded 前切換到其他頁面，會導致觸發 Loaded 時再次切換一次
    Private Sub PageOtherLeft_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        '雲海紀元：更多頁只保留「致謝」，直接選定關於頁
        If IsLoad Then Return
        IsLoad = True
        PageSetupUI.HiddenRefresh()
        If IsPageSwitched Then Return
        ItemAbout.SetChecked(True, False, False)
    End Sub
    Private Sub PageOtherLeft_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        IsPageSwitched = False
    End Sub

#Region "頁面切換"

    ''' <summary>
    ''' 當前頁面的編號。從 0 開始計算。
    ''' </summary>
    Public PageID As FormMain.PageSubType
    Public Sub New()
        InitializeComponent()
        '雲海紀元：預設子頁面為關於（致謝）
        PageID = FormMain.PageSubType.OtherAbout
    End Sub

    ''' <summary>
    ''' 勾選事件改變頁面。
    ''' </summary>
    Private Sub PageCheck(sender As FrameworkElement, e As RouteEventArgs) Handles ItemAbout.Check
        '尚未初始化控制元件屬性時，sender.Tag 為 Nothing，會導致切換到頁面 0
        If sender.Tag IsNot Nothing Then PageChange(Val(sender.Tag))
    End Sub

    Public Function PageGet(Optional ID As FormMain.PageSubType = -1)
        If ID = -1 Then ID = PageID
        Select Case ID
            Case FormMain.PageSubType.OtherHelp
                '幫助頁已從更多選單移除，但仍保留供事件（如開啟幫助）導航
                If FrmOtherHelp Is Nothing Then FrmOtherHelp = New PageOtherHelp
                Return FrmOtherHelp
            Case FormMain.PageSubType.OtherAbout
                If FrmOtherAbout Is Nothing Then FrmOtherAbout = New PageOtherAbout
                Return FrmOtherAbout
            Case FormMain.PageSubType.OtherTest
                If FrmOtherTest Is Nothing Then FrmOtherTest = New PageOtherTest
                Return FrmOtherTest
            Case Else
                If FrmOtherAbout Is Nothing Then FrmOtherAbout = New PageOtherAbout
                Return FrmOtherAbout
        End Select
    End Function

    ''' <summary>
    ''' 切換現有頁面。
    ''' </summary>
    Public Sub PageChange(ID As FormMain.PageSubType)
        If PageID = ID Then Return
        AniControlEnabled += 1
        IsPageSwitched = True
        Try
            PageChangeRun(PageGet(ID))
            PageID = ID
        Catch ex As Exception
            Logger.Error(ex, $"切換分頁面失敗（ID {ID}）")
        Finally
            AniControlEnabled -= 1
        End Try
    End Sub
    Private Shared Sub PageChangeRun(Target As MyPageRight)
        AniStop("FrmMain PageChangeRight") '停止主頁面的右頁面切換動畫，防止它與本動畫一起觸發多次 PageOnEnter
        If Target.Parent IsNot Nothing Then Target.SetValue(ContentPresenter.ContentProperty, Nothing)
        FrmMain.PageRight = Target
        CType(FrmMain.PanMainRight.Child, MyPageRight).PageOnExit()
        AniStart({
                         AaCode(Sub()
                                    CType(FrmMain.PanMainRight.Child, MyPageRight).PageOnForceExit()
                                    FrmMain.PanMainRight.Child = FrmMain.PageRight
                                    FrmMain.PageRight.Opacity = 0
                                End Sub, 130),
                         AaCode(Sub()
                                    '延遲觸發頁面通用動畫，以使得在 Loaded 事件中載入的控制元件得以處理
                                    FrmMain.PageRight.Opacity = 1
                                    FrmMain.PageRight.PageOnEnter()
                                End Sub, 30, True)
                     }, "PageLeft PageChange")
    End Sub

#End Region

    '幫助重新整理（幫助頁已從更多選單移除，但保留供既有事件呼叫）
    Public Shared Sub RefreshHelp()
        If FrmOtherHelp Is Nothing Then Return
        Settings.Set("SystemHelpVersion", 0) '強制重新解壓檔案
        FrmOtherHelp.PageLoaderRestart()
        FrmOtherHelp.SearchBox.Text = ""
    End Sub

    '提交反饋（保留供設定頁「回報 Bug」呼叫）
    Public Shared Sub TryFeedback()
        If False.Equals(PageSetupSystem.IsLauncherNewest) Then
            If MyMsgBox($"你的啟動器不是最新版，因此無法提交反饋。{vbCrLf}請在更新後，確認該問題在最新版中依然存在，然後再提交反饋。", "無法提交反饋", "更新", "取消") = 1 Then
                UpdateCheckByButton()
            End If
            Return
        End If
        Select Case MyMsgBox("在提交新反饋前，建議先搜尋反饋列表，以避免重複提交。" & vbCrLf & "如果無法開啟該網頁，請使用 VPN 改善網路環境。",
                    "反饋", "提交新反饋", "檢視反饋列表", "取消")
            Case 1
                Feedback(True, False)
            Case 2
                OpenWebsite("https://github.com/Meloong-Git/PCL/issues/")
        End Select
    End Sub

End Class

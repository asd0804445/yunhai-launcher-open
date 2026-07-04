Class PageSetupSystem


    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重複載入部分
        PanBack.ScrollToHome()

        If BuildType = BuildTypes.Release Then
            PanDonate.Visibility = Visibility.Collapsed
        Else
            PanDonate.Visibility = Visibility.Visible
            ItemSystemUpdateDownload.Content = "在有新版本時自動下載（更新快照版前需要先輸入土豆碼）"
        End If

        '非重複載入部分
        Static IsLoaded As Boolean = False
        If IsLoaded Then Return
        IsLoaded = True

        AniControlEnabled += 1
        Reload()
        SliderLoad()
        AniControlEnabled -= 1

    End Sub
    Public Sub Reload()
        SettingService.RefreshSettings(Me)
    End Sub
    Public Sub Reset()
        Try
            SettingService.ResetSettings(Me)
            Logger.Info("已初始化啟動器頁設定")
            Hint("已初始化啟動器頁設定！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化啟動器頁設定失敗", LogBehavior.Alert)
        End Try
        Reload()
    End Sub

    '滑動條
    Private Sub SliderLoad()
        SliderDownloadThread.GetHintText = Function(v) v + 1
        SliderDownloadSpeed.GetHintText =
        Function(v)
            Select Case v
                Case Is <= 14
                    Return (v + 1) * 0.1 & " M/s"
                Case Is <= 31
                    Return (v - 11) * 0.5 & " M/s"
                Case Is <= 41
                    Return (v - 21) & " M/s"
                Case Else
                    Return "無限制"
            End Select
        End Function
        SliderDebugAnim.GetHintText = Function(v) If(v > 29, "關閉", (v / 10 + 0.1) & "x")
    End Sub
    Private Sub SliderDownloadThread_PreviewChange(sender As Object, e As RouteEventArgs) Handles SliderDownloadThread.PreviewChange
        If SliderDownloadThread.Value < 100 Then Return
        If Not Settings.Get(Of Boolean)("HintDownloadThread") Then
            Settings.Set("HintDownloadThread", True)
            MyMsgBox("如果設定過多的下載執行緒，可能會導致下載時出現非常嚴重的卡頓。" & vbCrLf &
                     "一般設定 64 執行緒即可滿足大多數下載需求，除非你知道你在幹什麼，否則不建議設定更多的執行緒數！", "警告", "我知道了", IsWarn:=True)
        End If
    End Sub

    '識別碼/土豆碼替代入口
    Private Sub BtnSystemIdentify_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSystemIdentify.Click
        ClipboardSet(Identify)
    End Sub
    Private Sub BtnSystemUnlock_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSystemUnlock.Click
        InputPotatoCode(False)
    End Sub

    '除錯模式
    Private Sub CheckDebugMode_Change() Handles CheckDebugMode.Change
        If AniControlEnabled = 0 Then Hint("部分除錯資訊將在重新整理或啟動器重啟後切換顯示！",, False)
    End Sub

    '自動更新
    Private Sub ComboSystemActivity_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboSystemActivity.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        If ComboSystemActivity.SelectedIndex <> 2 Then Return
        If MyMsgBox("若選擇此項，即使在將來出現嚴重問題時，你也無法獲取相關通知。" & vbCrLf &
                    "例如，如果發現某個版本遊戲存在嚴重 Bug，你可能就會因為無法得到通知而導致無法預知的後果。" & vbCrLf & vbCrLf &
                    "一般選擇 僅在有重要通知時顯示公告 就可以讓你儘量不受打擾了。" & vbCrLf &
                    "除非你在製作伺服器整合包，或時常手動更新啟動器，否則極度不推薦選擇此項！", "警告", "我知道我在做什麼", "取消", IsWarn:=True) = 2 Then
            If e.RemovedItems.Count > 0 Then ComboSystemActivity.SelectedItem = e.RemovedItems(0)
        End If
    End Sub
    Private Sub ComboSystemUpdate_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboSystemUpdate.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        If ComboSystemUpdate.SelectedIndex <> 3 Then Return
        If MyMsgBox("若選擇此項，即使在啟動器將來出現嚴重問題時，你也無法獲取更新並獲得修復。" & vbCrLf &
                    "例如，如果官方修改了登入方式，從而導致現有啟動器無法登入，你可能就會因為無法更新而無法開始遊戲。" & vbCrLf & vbCrLf &
                    "一般選擇 僅在有重大漏洞更新時顯示提示 就可以讓你儘量不受打擾了。" & vbCrLf &
                    "除非你在製作伺服器整合包，或時常手動更新啟動器，否則極度不推薦選擇此項！", "警告", "我知道我在做什麼", "取消", IsWarn:=True) = 2 Then
            If e.RemovedItems.Count > 0 Then ComboSystemUpdate.SelectedItem = e.RemovedItems(0)
        End If
    End Sub
    Private Sub BtnSystemUpdate_Click(sender As Object, e As EventArgs) Handles BtnSystemUpdate.Click
        UpdateCheckByButton()
    End Sub
    ''' <summary>
    ''' 啟動器是否已經是最新版？
    ''' 若返回 Nothing，則代表無更新快取檔案或出錯。
    ''' </summary>
    Public Shared Function IsLauncherNewest() As Boolean?
        Try
            '確認伺服器公告是否正常
            Dim ServerContent As String = If(FileUtils.TryReadAsString(PathTemp & "Cache\Notice.cfg"), "")
            If ServerContent.Split("|").Count < 3 Then Return Nothing
            '確認是否為最新
            Return ServerContent.Split("|")(If(BuildType = BuildTypes.Release, 2, 1)) <= VersionCode
        Catch ex As Exception
            Logger.Error(ex, "確認啟動器更新失敗")
            Return Nothing
        End Try
    End Function

#Region "匯出 / 匯入設定"

    Private Sub BtnSystemSettingExp_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSystemSettingExp.Click
        Hint("該功能尚在開發中！")
    End Sub
    Private Sub BtnSystemSettingImp_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSystemSettingImp.Click
        Hint("該功能尚在開發中！")
    End Sub

#End Region

End Class

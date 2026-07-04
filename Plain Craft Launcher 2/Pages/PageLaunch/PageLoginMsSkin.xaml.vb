Public Class PageLoginMsSkin

    Public Sub New()
        InitializeComponent()
        Skin.Loader = PageLaunchLeft.SkinMs
    End Sub
    Private Sub PageLoginLegacy_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        Skin.Loader.Start()
    End Sub

    ''' <summary>
    ''' 重新整理頁面顯示的所有資訊。
    ''' </summary>
    Public Sub Reload(KeepInput As Boolean)
        TextName.Text = Settings.Get(Of String)("CacheMsV2Name")
        '皮膚在 Loaded 載入
    End Sub
    ''' <summary>
    ''' 獲取當前頁面的登入資訊。
    ''' </summary>
    Public Shared Function GetLoginData() As McLoginMs
        If McLoginMsLoader.State = LoadState.Finished Then
            Return New McLoginMs With {.OAuthRefreshToken = Settings.Get(Of String)("CacheMsV2OAuthRefresh"), .UserName = Settings.Get(Of String)("CacheMsV2Name"), .AccessToken = Settings.Get(Of String)("CacheMsV2Access"), .Uuid = Settings.Get(Of String)("CacheMsV2Uuid"), .ProfileJson = Settings.Get(Of String)("CacheMsV2ProfileJson")}
        Else
            Return New McLoginMs With {.OAuthRefreshToken = Settings.Get(Of String)("CacheMsV2OAuthRefresh"), .UserName = Settings.Get(Of String)("CacheMsV2Name")}
        End If
    End Function

#Region "下邊欄其他內容"

    '顯示/隱藏控制
    Private Sub ShowPanel(sender As Object, e As MouseEventArgs) Handles PanData.MouseEnter
        AniStart(AaOpacity(PanButtons, 1 - PanButtons.Opacity, 120), "PageLoginMsSkin Button")
    End Sub
    Public Sub HidePanel() Handles PanData.MouseLeave
        If BtnEdit.ContextMenu.IsOpen OrElse BtnSkin.ContextMenu.IsOpen OrElse PanData.IsMouseOver Then Return
        AniStart(AaOpacity(PanButtons, -PanButtons.Opacity, 120), "PageLoginMsSkin Button")
    End Sub

    '修改賬號資訊
    Private Sub BtnEdit_Click(sender As Object, e As EventArgs) Handles BtnEdit.Click
        BtnEdit.ContextMenu.IsOpen = True
    End Sub

    '退出登入
    Private Sub BtnExit_Click() Handles BtnExit.Click
        Settings.Set("CacheMsV2OAuthRefresh", "")
        Settings.Set("CacheMsV2Access", "")
        Settings.Set("CacheMsV2ProfileJson", "")
        Settings.Set("CacheMsV2Uuid", "")
        Settings.Set("CacheMsV2Name", "")
        Settings.Set("CacheMsV2Expires", 0L)
        McLoginMsLoader.Interrupt()
        FrmLaunchLeft.RefreshPage(False, True)
    End Sub

#End Region

#Region "皮膚/披風"

    '展開
    Private Sub BtnSkin_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkin.Click
        BtnSkin.ContextMenu.IsOpen = True
    End Sub

    '修改皮膚
    Private IsChanging As Boolean = False
    Public Sub BtnSkinEdit_Click(sender As Object, e As RoutedEventArgs)
        '檢查條件，獲取新皮膚
        If IsChanging Then
            Hint("正在更改皮膚中，請稍候！")
            Return
        End If
        If McLoginLoader.State = LoadState.Failed Then
            Hint("登入失敗，無法更改皮膚！", HintType.Red)
            Return
        End If
        Dim SkinInfo As McSkinInfo = McSkinSelect()
        If Not SkinInfo.IsVaild Then Return
        Hint("正在更改皮膚……")
        IsChanging = True
        '開始實際獲取
        RunInNewThread(Sub() EditSkin(SkinInfo), "Ms Skin Upload")
    End Sub
    Private Sub EditSkin(SkinInfo As McSkinInfo)
Retry:
        Try
            Do While McLoginMsLoader.State = LoadState.Loading '等待登入結束
                Thread.Sleep(10)
            Loop
            If McLoginMsLoader.State = LoadState.Failed Then Throw New Exception("登入失敗", McLoginMsLoader.Error)
            Dim AccessToken As String = Settings.Get(Of String)("CacheMsV2Access")
            Dim Uuid As String = Settings.Get(Of String)("CacheMsV2Uuid")
            Dim Result As String = Nothing
            ResilientUtils.Retry( 'MultipartFormDataContent 在一次請求後就會被 Dispose，所以不能直接 Retry（#8397）
            Sub()
                Result = NetRequestByClient("https://api.minecraftservices.com/minecraft/profile/skins", HttpMethod.Post,
                    Content:=New Net.Http.MultipartFormDataContent From {
                        {New Net.Http.StringContent(If(SkinInfo.IsSlim, "slim", "classic")), "variant"},
                        {New Net.Http.ByteArrayContent(FileUtils.ReadAsBytes(SkinInfo.LocalFile)), "file", PathUtils.GetLastPart(SkinInfo.LocalFile)}
                    },
                    Headers:={{"Authorization", "Bearer " & AccessToken}, {"Accept", "*/*"}, {"User-Agent", "MojangSharp/0.1"}})
            End Sub, 3)
            If Result.Contains("request requires user authentication") Then
                Hint("正在重新登入，將在登入後自動更改皮膚……")
                McLoginMsLoader.Start(GetLoginData(), IsForceRestart:=True)
                GoTo Retry
            End If
            '獲取新皮膚地址
            Logger.Info($"皮膚修改返回值：{vbCrLf}{Result}")
            Dim ResultJson As JObject = GetJson(Result)
            If ResultJson.ContainsKey("errorMessage") Then Throw New Exception(ResultJson("errorMessage").ToString) '#5309
            For Each Skin As JObject In ResultJson("skins")
                If Skin("state").ToString = "ACTIVE" Then
                    MySkin.ReloadCache(Skin("url"))
                    Return
                End If
            Next
            Throw New Exception("未知錯誤（" & Result & "）")
        Catch ex As Exception
            If TypeOf ex Is HttpRequestCodeException Then
                Dim requestException As HttpRequestCodeException = CType(ex, HttpRequestCodeException)
                Select Case requestException.StatusCode
                    Case HttpStatusCode.BadRequest
                        Logger.Warn(ex, "更改皮膚時遭遇 400 錯誤")
                        If requestException.Response?.Contains("""error""") Then
                            Hint("更改皮膚失敗：" & GetJson(requestException.Response)("error").ToString, HintType.Red)
                            Return
                        ElseIf requestException.Response?.Contains("""errorMessage""") Then
                            Hint("更改皮膚失敗：" & GetJson(requestException.Response)("errorMessage").ToString, HintType.Red)
                            Return
                        End If
                    Case HttpStatusCode.Unauthorized
                        Logger.Warn(ex, "更改皮膚時遭遇 401 錯誤")
                        Hint("正在重新登入，將在登入後自動更改皮膚……")
                        McLoginMsLoader.Start(GetLoginData(), IsForceRestart:=True)
                        GoTo Retry
                End Select
            ElseIf ex.IsBadNetwork Then
                Hint("更改皮膚失敗：連線 Mojang 伺服器超時，請稍後再試，或使用 VPN 改善網路環境", HintType.Red)
            Else
                Logger.Error(ex, "更改皮膚失敗", LogBehavior.Toast)
            End If
        Finally
            IsChanging = False
        End Try
    End Sub

    '儲存皮膚
    Public Sub BtnSkinSave_Click(sender As Object, e As RoutedEventArgs)
        Skin.BtnSkinSave_Click()
    End Sub

    '重新整理頭像
    Public Sub BtnSkinRefresh_Click(sender As Object, e As RoutedEventArgs)
        Skin.RefreshClick()
    End Sub

    '修改披風
    Public Sub BtnSkinCape_Click(sender As Object, e As RoutedEventArgs)
        Skin.BtnSkinCape_Click()
    End Sub

    '重新整理披風
    Public Sub BtnSkinCapeRefresh_Click(sender As Object, e As RoutedEventArgs)
        RunInThread(
        Sub()
            Try
                Hint("正在重新整理披風列表……")
                If McLaunchLoader.State = LoadState.Loading Then
                    McLoginMsLoader.WaitForExit()
                Else
                    McLoginMsLoader.WaitForExit(GetLoginData(), IsForceRestart:=True)
                End If
                Hint("已重新整理披風列表！", HintType.Green)
            Catch ex As Exception
                Logger.Error(ex, "重新整理披風列表失敗", LogBehavior.Toast)
            End Try
        End Sub)
    End Sub

#End Region

End Class

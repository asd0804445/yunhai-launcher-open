Public Class MySkin

    '事件
    Public Event Click(sender As Object, e As MouseButtonEventArgs)

    '皮膚儲存
    Private _Address As String
    Public Property Address As String
        Get
            Return _Address
        End Get
        Set(value As String)
            _Address = value
            ToolTip = If(_Address = "", "載入中", "點選更換皮膚（右鍵檢視更多選項）")
        End Set
    End Property
    Public Loader As LoaderTask(Of (String, String), String)

    '控制元件動畫
    Private Sub PanSkin_MouseEnter(sender As Object, e As MouseEventArgs) Handles Me.MouseEnter
        AniStart(AaOpacity(ShadowSkin, 0.8 - ShadowSkin.Opacity, 200, 100), "Skin Shadow")
    End Sub
    Private Sub PanSkin_MouseLeave(sender As Object, e As MouseEventArgs) Handles Me.MouseLeave
        AniStart(AaOpacity(ShadowSkin, 0.2 - ShadowSkin.Opacity, 200), "Skin Shadow")
        IsSkinMouseDown = False
        AniStart(AaScaleTransform(Me, 1 - CType(Me.RenderTransform, ScaleTransform).ScaleX, 60,, New AniEaseOutFluent), "Skin Scale")
    End Sub

    '點選
    Private IsSkinMouseDown As Boolean = False
    Private Sub PanSkin_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonDown
        IsSkinMouseDown = True
        AniStart(AaScaleTransform(Me, 0.9 - CType(Me.RenderTransform, ScaleTransform).ScaleX, 60,, New AniEaseOutFluent), "Skin Scale")
    End Sub
    Private Sub PanSkin_MouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonUp
        AniStart(AaScaleTransform(Me, 1 - CType(Me.RenderTransform, ScaleTransform).ScaleX, 60,, New AniEaseOutFluent), "Skin Scale")
        If IsSkinMouseDown Then
            IsSkinMouseDown = False
            RaiseEvent Click(sender, e)
        End If
    End Sub

    '儲存皮膚
    Public Sub BtnSkinSave_Click() Handles BtnSkinSave.Click
        Save(Loader)
    End Sub
    Public Shared Sub Save(Loader As LoaderTask(Of (String, String), String))
        Dim Address = Loader.Output
        If Not Loader.State = LoadState.Finished Then
            Hint("皮膚正在獲取中，請稍候！", HintType.Red)
            If Not Loader.State = LoadState.Loading Then Loader.Start()
            Return
        End If
        Try
            Dim FileAddress As String = Dialogs.SaveFile("選取儲存皮膚的位置", PathUtils.GetLastPart(Address), filter:={("png", "皮膚圖片檔案")})
            If FileAddress Is Nothing Then Return
            If FileAddress.Contains("\") Then
                FileUtils.Delete(FileAddress)
                If Address.StartsWithF(PathImage) Then
                    Dim Image As New MyBitmap(Address)
                    Image.Save(FileAddress)
                Else
                    FileUtils.Copy(Address, FileAddress)
                End If
                Hint("皮膚儲存成功！", HintType.Green)
            End If
        Catch ex As Exception
            Logger.Error(ex, "儲存皮膚失敗", LogBehavior.Toast)
        End Try
    End Sub
    Private Sub BtnSkinSave_Checked(sender As MyMenuItem, e As RoutedEventArgs) Handles BtnSkinSave.Checked
        sender.IsEnabled = Address = ""
    End Sub

    ''' <summary>
    ''' 載入皮膚。
    ''' </summary>
    Public Sub Load()
        Try
            '檢查檔案存在
            Address = Loader.Output
            If String.IsNullOrEmpty(Address) Then Throw New Exception("皮膚載入器 " & Loader.Name & " 沒有輸出")
            If Not Address.StartsWithF(PathImage) AndAlso Not FileUtils.Exists(Address) Then Throw New FileNotFoundException("皮膚檔案未找到", Address)
            '載入
            Dim Image As MyBitmap
            Try
                Image = New MyBitmap(Address)
            Catch ex As Exception '#2272
                Logger.Error(ex, $"皮膚檔案已損壞：{Address}", LogBehavior.Toast)
                FileUtils.Delete(Address)
                Return
            End Try
            ImgBack.Tag = Address
            '大小檢查
            Dim Scale As Integer = Image.Pic.Width / 64
            If Image.Pic.Width < 32 OrElse Image.Pic.Height < 32 Then
                ImgFore.Source = Nothing : ImgBack.Source = Nothing
                Throw New Exception("圖片大小不足，長為 " & Image.Pic.Height & "，寬為 " & Image.Pic.Width)
            End If
            '頭髮層（附加層）
            If Image.Pic.Width >= 64 AndAlso Image.Pic.Height >= 32 Then
                If (Image.Pic.GetPixel(1, 1).A = 0 OrElse '如果圖片中有任何透明畫素（避免純色白底）
                    Image.Pic.GetPixel(Image.Pic.Width - 1, Image.Pic.Height - 1).A = 0 OrElse
                    Image.Pic.GetPixel(Image.Pic.Width - 2, Image.Pic.Height / 2 - 2).A = 0) OrElse
                   (Image.Pic.GetPixel(1, 1) <> Image.Pic.GetPixel(Scale * 41, Scale * 9) AndAlso '或是頭部顏色和透明區均不一樣
                    Image.Pic.GetPixel(Image.Pic.Width - 1, Image.Pic.Height - 1) <> Image.Pic.GetPixel(Scale * 41, Scale * 9) AndAlso
                    Image.Pic.GetPixel(Image.Pic.Width - 2, Image.Pic.Height / 2 - 2) <> Image.Pic.GetPixel(Scale * 41, Scale * 9)) Then
                    ImgFore.Source = Image.Clip(Scale * 40, Scale * 8, Scale * 8, Scale * 8)
                Else
                    ImgFore.Source = Nothing
                End If
            Else
                ImgFore.Source = Nothing
            End If
            '臉層
            ImgBack.Source = Image.Clip(Scale * 8, Scale * 8, Scale * 8, Scale * 8)
            Logger.Info($"載入頭像成功：{Loader.Name}")
        Catch ex As Exception
            Logger.Error(ex, $"載入頭像失敗（{If(Address, "null")},{Loader.Name}）", LogBehavior.Toast)
        End Try
    End Sub
    ''' <summary>
    ''' 清空皮膚。
    ''' </summary>
    Public Sub Clear()
        Address = ""
        ImgFore.Source = Nothing
        ImgBack.Source = Nothing
    End Sub

    '重新整理快取
    Public Sub RefreshClick() Handles BtnSkinRefresh.Click
        RefreshCache(Loader)
    End Sub
    ''' <summary>
    ''' 重新整理皮膚快取。
    ''' </summary>
    Public Shared Sub RefreshCache(Optional sender As LoaderTask(Of (String, String), String) = Nothing)
        Dim HasLoaderRunning As Boolean = False
        For Each SkinLoader In PageLaunchLeft.SkinLoaders
            If SkinLoader.State = LoadState.Loading Then
                HasLoaderRunning = True : Exit For
            End If
        Next
        If FrmLaunchLeft IsNot Nothing AndAlso HasLoaderRunning Then
            '由於 Interrupt 不是即時的，暫時不會釋放檔案，會導致刪除報錯，故只能取消執行
            Hint("有正在獲取中的皮膚，請稍後再試！", HintType.Blue)
        Else
            RunInThread(
            Sub()
                Try
                    Hint("正在重新整理皮膚……")
                    '清空快取
                    Logger.Info("正在清空皮膚快取")
                    If DirectoryUtils.Exists(PathTemp & "Cache\Skin") Then DirectoryUtils.Delete(PathTemp & "Cache\Skin")
                    If DirectoryUtils.Exists(PathTemp & "Cache\Uuid") Then DirectoryUtils.Delete(PathTemp & "Cache\Uuid")
                    IniClearCache(PathTemp & "Cache\Skin\IndexMs.ini")
                    IniClearCache(PathTemp & "Cache\Skin\IndexNide.ini")
                    IniClearCache(PathTemp & "Cache\Skin\IndexAuth.ini")
                    IniClearCache(PathTemp & "Cache\Uuid\Mojang.ini")
                    '重新整理控制元件
                    For Each SkinLoader In If(sender IsNot Nothing, {sender}, {PageLaunchLeft.SkinLegacy, PageLaunchLeft.SkinMs})
                        SkinLoader.WaitForExit(IsForceRestart:=True)
                    Next
                    Hint("已重新整理皮膚！", HintType.Green)
                Catch ex As Exception
                    Logger.Error(ex, "重新整理皮膚快取失敗", LogBehavior.Alert)
                End Try
            End Sub)
        End If
    End Sub
    ''' <summary>
    ''' 在更換正版皮膚後，重新整理正版皮膚。
    ''' </summary>
    ''' <param name="SkinAddress">新的正版皮膚完整地址。</param>
    Public Shared Sub ReloadCache(SkinAddress As String)
        RunInThread(
        Sub()
            Try
                '更新快取
                WriteIni(PathTemp & "Cache\Skin\IndexMs.ini", Settings.Get(Of String)("CacheMsV2Uuid"), SkinAddress)
                Logger.Info($"已寫入皮膚地址快取 {Settings.Get(Of String)("CacheMsV2Uuid")} -> {SkinAddress}")
                '重新整理控制元件
                For Each SkinLoader In {PageLaunchLeft.SkinMs, PageLaunchLeft.SkinLegacy}
                    SkinLoader.WaitForExit(IsForceRestart:=True)
                Next
                '完成提示
                Hint("更改皮膚成功！", HintType.Green)
            Catch ex As Exception
                Logger.Error(ex, "更改正版皮膚後重新整理皮膚失敗")
            End Try
        End Sub)
    End Sub

    '披風
    Public Property HasCape As Boolean
        Get
            Return BtnSkinCape.Visibility = Visibility.Collapsed
        End Get
        Set(value As Boolean)
            If value Then
                BtnSkinCape.Visibility = Visibility.Visible
            Else
                BtnSkinCape.Visibility = Visibility.Collapsed
            End If
        End Set
    End Property
    Private IsChanging As Boolean = False
    Public Sub BtnSkinCape_Click() Handles BtnSkinCape.Click
        '檢查條件，獲取新披風
        If IsChanging Then
            Hint("正在更改披風中，請稍候！")
            Return
        End If
        If McLoginMsLoader.State = LoadState.Failed Then
            Hint("登入失敗，無法更改披風！", HintType.Red)
            Return
        End If
        If McLoginMsLoader.State <> LoadState.Finished Then Hint("正在獲取披風列表，請稍候……")
        IsChanging = True
        '開始實際獲取
        RunInNewThread(
        Sub()
Retry:
            Try
                '獲取登入資訊
                If McLoginMsLoader.State <> LoadState.Finished Then McLoginMsLoader.WaitForExit(PageLoginMsSkin.GetLoginData())
                If McLoginMsLoader.State <> LoadState.Finished Then
                    Hint("登入失敗，無法更改披風！", HintType.Red)
                    Return
                End If
                Dim AccessToken As String = McLoginMsLoader.Output.AccessToken
                Dim Uuid As String = McLoginMsLoader.Output.Uuid
                Dim SkinData As JObject = GetJson(McLoginMsLoader.Output.ProfileJson)
                '獲取玩家的所有披風
                Dim SelectedIndex As Integer? = Nothing
                RunInUiWait(
                Sub()
                    Try
                        Dim CapeNames As New Dictionary(Of String, String) From {
                            {"Migrator", "遷移者披風"}, {"MapMaker", "Realms 地圖製作者披風"}, {"Moderator", "Mojira 管理員披風"},
                            {"Translator-Chinese", "Crowdin 中文翻譯者披風"}, {"Translator", "Crowdin 翻譯者披風"}, {"Cobalt", "Cobalt 披風"},
                            {"Vanilla", "原版披風"}, {"Minecon2011", "Minecon 2011 參與者披風"}, {"Minecon2012", "Minecon 2012 參與者披風"},
                            {"Minecon2013", "Minecon 2013 參與者披風"}, {"Minecon2015", "Minecon 2015 參與者披風"}, {"Minecon2016", "Minecon 2016 參與者披風"},
                            {"Cherry Blossom", "櫻花披風"}, {"15th Anniversary", "15 週年紀念披風"}, {"Purple Heart", "紫色心形披風"},
                            {"Follower's", "追隨者披風"}, {"MCC 15th Year", "MCC 15 週年披風"}, {"Minecraft Experience", "村民救援披風"},
                            {"Mojang Office", "Mojang 辦公室披風"}, {"Home", "家園披風"}, {"Menace", "入侵披風"}, {"Yearn", "渴望披風"},
                            {"Common", "普通披風"}, {"Pan", "薄煎餅披風"}, {"Founder's", "創始人披風"}, {"Copper", "銅披風"}, {"Zombie Horse", "殭屍馬披風"}, {"Builder", "建造者披風"}, {"Crafter", "工匠披風"}
                        }
                        Dim SelectionControl As New List(Of IMyRadio) From {
                            New MyRadioBox With {.Text = "無披風", .Checked = Not SkinData("capes").Any(Function(c) c("state")?.ToString = "ACTIVE")}}
                        For Each Cape In SkinData("capes")
                            Dim CapeName As String = Cape("alias").ToString
                            If CapeNames.ContainsKey(CapeName) Then CapeName = CapeNames(CapeName)
                            SelectionControl.Add(New MyRadioBox With {.Text = CapeName, .Checked = Cape("state")?.ToString = "ACTIVE"})
                        Next
                        SelectedIndex = MyMsgBoxSelect(SelectionControl, "選擇披風", "確定", "取消")
                    Catch ex As Exception
                        Logger.Error(ex, "獲取玩家皮膚列表失敗")
                    End Try
                End Sub)
                If SelectedIndex Is Nothing Then Return
                '傳送請求
                Dim Result As String = NetRequestByClientRetry("https://api.minecraftservices.com/minecraft/profile/capes/active",
                    If(SelectedIndex = 0, HttpMethod.Delete, HttpMethod.Put),
                    Content:=If(SelectedIndex = 0, "", New JObject(New JProperty("capeId", SkinData("capes")(SelectedIndex - 1)("id"))).ToString(0)),
                    ContentType:="application/json",
                    Headers:={{"Authorization", "Bearer " & AccessToken}})
                If Result.Contains("""errorMessage""") Then
                    Hint("更改披風失敗：" & GetJson(Result)("errorMessage").ToString, HintType.Red)
                    Return
                Else
                    Hint("更改披風成功！", HintType.Green)
                    '更新當前選擇的披風
                    For Each Cape In SkinData("capes")
                        Cape("state") = "INACTIVE"
                    Next
                    If SelectedIndex > 0 Then SkinData("capes")(SelectedIndex - 1)("state") = "ACTIVE"
                    McLoginMsLoader.Output.ProfileJson = SkinData.ToString()
                    Settings.Set("CacheMsV2ProfileJson", McLoginMsLoader.Output.ProfileJson)
                End If
            Catch ex As Exception
                If TypeOf ex Is HttpRequestCodeException Then
                    Dim requestException As HttpRequestCodeException = CType(ex, HttpRequestCodeException)
                    Select Case requestException.StatusCode
                        Case HttpStatusCode.BadRequest
                            Logger.Warn(ex, "更改披風時遭遇 400 錯誤")
                            If requestException.Response?.Contains("""error""") Then
                                Hint("更改披風失敗：" & GetJson(requestException.Response)("error").ToString, HintType.Red)
                                Return
                            ElseIf requestException.Response?.Contains("""errorMessage""") Then
                                Hint("更改披風失敗：" & GetJson(requestException.Response)("errorMessage").ToString, HintType.Red)
                                Return
                            End If
                        Case HttpStatusCode.Unauthorized
                            Logger.Warn(ex, "更改披風時遭遇 401 錯誤")
                            Hint("正在重新登入，將在登入後自動更改披風……")
                            McLoginMsLoader.Start(PageLoginMsSkin.GetLoginData(), IsForceRestart:=True)
                            GoTo Retry
                    End Select
                ElseIf ex.IsBadNetwork Then
                    Hint("更改披風失敗：連線 Mojang 伺服器超時，請稍後再試，或使用 VPN 改善網路環境", HintType.Red)
                Else
                    Logger.Error(ex, "更改披風失敗", LogBehavior.Toast)
                End If
            Finally
                IsChanging = False
            End Try
        End Sub, "Cape Change")
    End Sub

End Class

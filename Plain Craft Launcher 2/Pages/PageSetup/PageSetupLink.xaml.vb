Public Class PageSetupLink

    Private Sub PageSetupLink_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重複載入部分
        PanBack.ScrollToHome()

        '非重複載入部分
        Static IsLoaded As Boolean = False
        If IsLoaded Then Return
        IsLoaded = True

        AniControlEnabled += 1
        Reload()
        AniControlEnabled -= 1

    End Sub
    Public Sub Reload()
        SettingService.RefreshSettings(Me)
    End Sub

    '初始化
    Public Sub Reset()
        Try
            SettingService.ResetSettings(Me)
            Logger.Info("已初始化聯機頁設定")
            Hint("已初始化聯機頁設定！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化聯機頁設定失敗", LogBehavior.Alert)
        End Try
        Reload()
    End Sub

End Class

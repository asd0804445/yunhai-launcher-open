Public Class PageOtherHelpDetail
    Implements IRefreshable
    Public Entry As HelpEntry

    Public Sub Refresh() Implements IRefreshable.Refresh
        Init(New HelpEntry(Entry.RawPath))
    End Sub

    Private Sub PageOtherHelpDetail_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToTop()
    End Sub

    ''' <summary>
    ''' 根據特定幫助項初始化頁面 UI，返回是否成功載入。
    ''' </summary>
    Public Function Init(Entry As HelpEntry) As Boolean
        Dim Content = If(Entry.XamlContent, "")
        If Content = "" Then Throw New Exception("幫助 xaml 檔案為空")
        Try
            '修改時應同時修改 PageLaunchRight.LoadContent
            Content = ArgumentReplace(Content, AddressOf EscapeUtils.XmlEscape)
            Do While Content.Contains("xmlns")
                Content = Content.RegexReplace("xmlns[^""']*(""|')[^""']*(""|')", "").Replace("xmlns", "") '禁止宣告名稱空間
            Loop
            Content = "<StackPanel xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:sys=""clr-namespace:System;assembly=mscorlib"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" xmlns:local=""clr-namespace:PCL;assembly=Plain Craft Launcher 2"" xmlns:core=""clr-namespace:MeloongCore;assembly=MeloongCore"" xmlns:corewpf=""clr-namespace:MeloongCore.Wpf;assembly=MeloongCore.Wpf"">" & Content & "</StackPanel>"
            Me.Entry = Entry
            PanCustom.Children.Clear()
            PanCustom.Children.Add(GetObjectFromXML(Content))
            Return True
        Catch ex As Exception
            Logger.Info($"自定義資訊內容：{vbCrLf}{Content}")
            Logger.Error(ex, "載入幫助 XAML 檔案失敗", LogBehavior.Alert)
            Return False
        End Try
    End Function

End Class

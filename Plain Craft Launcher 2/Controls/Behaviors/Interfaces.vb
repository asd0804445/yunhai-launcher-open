Imports System.Windows.Threading

''' <summary>
''' 指示頁面可以通過按下 F5 或以其他方式重新整理。
''' </summary>
Public Interface IRefreshable
    Sub Refresh()
End Interface

''' <summary>
''' 指示頁面可以處理未捕獲的異常。
''' </summary>
Public Interface IDispatcherUnhandledException
    Sub DispatcherUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs)
End Interface

''' <summary>
''' 指示該控制元件是可勾選的。
''' </summary>
Public Interface IMyRadio
    Event Check(sender As Object, e As RouteEventArgs)
    Event Changed(sender As Object, e As RouteEventArgs)
End Interface

'提供不同的輸入驗證方法，名稱以 Validate 開頭
Public Module ModValidate

    ''' <summary>
    ''' 進行輸入驗證，並返回錯誤原因。
    ''' 如果沒有錯誤則返回空字串。
    ''' </summary>
    Public Function Validate(Text As String, ValidateRules As IEnumerable(Of Validate)) As String
        Dim Result As String = ""
        For Each ValidateRule As Validate In ValidateRules
            Result = ValidateRule.Validate(Text)
            If Result Is Nothing Then Return ""
            If Result <> "" Then Return Result
        Next
        Return Result
    End Function

End Module

''' <summary>
''' 輸入驗證規則基類。要檢視所有的輸入驗證規則，可在輸入 Validate 後檢視自動補全。
''' </summary>
Public MustInherit Class Validate
    ''' <summary>
    ''' 驗證某字串是否符合驗證要求。若符合，返回空字串；若不符合，返回錯誤原因；若需要中斷檢查並直接通過，返回 Nothing。
    ''' </summary>
    Public MustOverride Function Validate(Str As String) As String
End Class

''' <summary>
''' 若為空則直接通過檢查。
''' </summary>
Public Class ValidateNullable
    Inherits Validate
    Public Sub New()
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If IsNothing(Str) OrElse String.IsNullOrEmpty(Str) Then Return Nothing
        Return ""
    End Function
End Class

''' <summary>
''' 不能為 Nothing 或空字串（不包括全空格檢查）。
''' </summary>
Public Class ValidateNullOrEmpty
    Inherits Validate
    Public Sub New()
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If IsNothing(Str) OrElse String.IsNullOrEmpty(Str) Then Return "輸入內容不能為空！"
        Return ""
    End Function
End Class

''' <summary>
''' 不能為 Nothing 或空字串（包括全空格檢查）。
''' </summary>
Public Class ValidateNullOrWhiteSpace
    Inherits Validate
    Public Sub New()
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If IsNothing(Str) OrElse String.IsNullOrWhiteSpace(Str) Then Return "輸入內容不能為空！"
        Return ""
    End Function
End Class

''' <summary>
''' 必須滿足正規表示式。
''' </summary>
Public Class ValidateRegex
    Inherits Validate
    Public Property Regex As String
    Public Property ErrorDescription As String = "正則檢查失敗！"
    Public Sub New()
    End Sub '用於 XAML 初始化
    Public Sub New(Regex As String, Optional ErrorDescription As String = "正則檢查失敗！")
        Me.Regex = Regex
        Me.ErrorDescription = ErrorDescription
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If Not Str.RegexCheck(Regex) Then Return ErrorDescription
        Return ""
    End Function
End Class

''' <summary>
''' 必須是一個完整網址。
''' </summary>
Public Class ValidateHttp
    Inherits Validate
    Public Sub New()
    End Sub '用於 XAML 初始化
    Public Overrides Function Validate(Str As String) As String
        If Str.EndsWithF("/") Then Str = Str.Substring(0, Str.Length - 1)
        If Not Str.RegexCheck("^(http[s]?)\://") Then Return "輸入的網址無效！"
        Return ""
    End Function
End Class

''' <summary>
''' 必須為整數。
''' </summary>
Public Class ValidateInteger
    Inherits Validate
    Public Property Min As Integer
    Public Property Max As Integer = Integer.MaxValue
    Public Sub New()
    End Sub '用於 XAML 初始化
    Public Sub New(Min As Integer, Max As Integer)
        Me.Min = Min
        Me.Max = Max
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If Str.Length > 9 Then Return "請輸入一個大小合理的數字！"
        Dim Valed As Integer
        If Not Integer.TryParse(Str, Valed) Then Return "請輸入一個整數！"
        If Valed > Max Then Return "不可超過 " & Max & "！"
        If Valed < Min Then Return "不可低於 " & Min & "！"
        Return ""
    End Function
End Class

''' <summary>
''' 長度限制。
''' </summary>
Public Class ValidateLength
    Inherits Validate
    Public Property Min As Integer = 0
    Public Property Max As Integer = Integer.MaxValue
    Public Sub New()
    End Sub '用於 XAML 初始化
    Public Sub New(Min As Integer, Optional Max As Integer = Integer.MaxValue)
        Me.Min = Min
        Me.Max = Max
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If Len(Str) <> Max AndAlso Max = Min Then Return $"長度必須為 {Max} 個字元！"
        If Len(Str) > Max Then Return $"長度最長為 {Max} 個字元！"
        If Len(Str) < Min Then Return $"長度至少需 {Min} 個字元！"
        Return ""
    End Function
End Class

''' <summary>
''' 不能包含某些特定字串。忽略大小寫。
''' </summary>
Public Class ValidateExcept
    Inherits Validate
    Public Property Excepts As New ObjectModel.Collection(Of String)
    Public Property ErrorMessage As String
    Public Sub New()
        ErrorMessage = "輸入內容不能包含 %"
    End Sub '用於 XAML 初始化
    Public Sub New(Excepts As ObjectModel.Collection(Of String), Optional ErrorMessage As String = "輸入內容不能包含 %")
        Me.Excepts = Excepts
        Me.ErrorMessage = ErrorMessage
    End Sub
    Public Sub New(Excepts As IEnumerable(Of String), Optional ErrorMessage As String = "輸入內容不能包含 %")
        Me.New(
            New ObjectModel.Collection(Of String)(New List(Of String)(Excepts)),
            ErrorMessage)
    End Sub
    Public Sub New(Excepts As IEnumerable(Of Char), Optional ErrorMessage As String = "輸入內容不能包含 %")
        Me.New(
            New ObjectModel.Collection(Of String)(Excepts.Select(Function(c) c.ToString).ToList),
            ErrorMessage)
    End Sub
    Public Overrides Function Validate(Str As String) As String
        For Each Ch As String In Excepts
            If Str.IndexOfF(Ch, True) >= 0 Then
                If IsNothing(ErrorMessage) Then ErrorMessage = ""
                Return ErrorMessage.Replace("%", Ch)
            End If
        Next
        Return ""
    End Function

End Class

''' <summary>
''' 不能與某些特定字串相同。
''' </summary>
Public Class ValidateExceptSame
    Inherits Validate
    Public Property Excepts As New ObjectModel.Collection(Of String)
    Public Property ErrorMessage As String
    Public Property IgnoreCase As Boolean = False
    Public Sub New()
    End Sub
    Public Sub New(Excepts As ObjectModel.Collection(Of String), Optional ErrorMessage As String = "輸入內容不能為 %", Optional IgnoreCase As Boolean = False)
        Me.Excepts = Excepts
        Me.ErrorMessage = ErrorMessage
        Me.IgnoreCase = IgnoreCase
    End Sub
    Public Sub New(Excepts As IEnumerable(Of String), Optional ErrorMessage As String = "輸入內容不能為 %", Optional IgnoreCase As Boolean = False)
        Me.New(
            New ObjectModel.Collection(Of String)(New List(Of String)(Excepts)),
            ErrorMessage, IgnoreCase)
    End Sub
    Public Sub New(Except As String, Optional ErrorMessage As String = "輸入內容不能為 %", Optional IgnoreCase As Boolean = False)
        Me.New(
            New ObjectModel.Collection(Of String) From {Except},
            ErrorMessage, IgnoreCase)
    End Sub
    Public Overrides Function Validate(Str As String) As String
        If Str Is Nothing Then Return ErrorMessage.Replace("%", "null")
        For Each Ch As String In Excepts
            If IgnoreCase Then
                If Str.Lower = Ch.Lower Then Return ErrorMessage.Replace("%", Ch)
            Else
                If Str.Equals(Ch) Then Return ErrorMessage.Replace("%", Ch) '使用 = 不確定是否會忽略大小寫
            End If
        Next
        Return ""
    End Function

End Class

''' <summary>
''' 必須為特定字串。
''' </summary>
Public Class ValidateSame
    Inherits Validate
    Public Property Required As String
    Public Property ErrorMessage As String
    Public Property IgnoreCase As Boolean = False
    Public Sub New()
    End Sub
    Public Sub New(Required As String, Optional ErrorMessage As String = "輸入內容有誤", Optional IgnoreCase As Boolean = False)
        Me.Required = Required
        Me.ErrorMessage = ErrorMessage
        Me.IgnoreCase = IgnoreCase
    End Sub
    Public Overrides Function Validate(Str As String) As String
        Return If(String.Compare(Str, Required, IgnoreCase) = 0, "", ErrorMessage)
    End Function

End Class

''' <summary>
''' 對資料夾名的粗略的特化檢測。
''' </summary>
Public Class ValidateFolderName
    Inherits Validate
    Public Property Folder As String
    Public Property UseMinecraftCharCheck As Boolean = True
    Public Property IgnoreCase As Boolean = True
    Private ReadOnly PathIgnore As IEnumerable(Of String)
    Public Sub New()
    End Sub
    Public Sub New(Folder As String, Optional UseMinecraftCharCheck As Boolean = True, Optional IgnoreCase As Boolean = True)
        Me.Folder = Folder
        Me.IgnoreCase = IgnoreCase
        Me.UseMinecraftCharCheck = UseMinecraftCharCheck
        On Error Resume Next
        PathIgnore = DirectoryUtils.GetDirectories(Folder, True)
    End Sub
    Public Overrides Function Validate(Str As String) As String
        Try
            '檢查是否為空
            Dim LengthCheck As String = New ValidateNullOrWhiteSpace().Validate(Str)
            If LengthCheck <> "" Then Return LengthCheck
            '檢查空格
            If Str.StartsWithF(" ") Then Return "資料夾名不能以空格開頭！"
            If Str.EndsWithF(" ") Then Return "資料夾名不能以空格結尾！"
            '檢查長度
            LengthCheck = New ValidateLength(1, 100).Validate(Str)
            If LengthCheck <> "" Then Return LengthCheck
            '檢查尾部小數點
            If Str.EndsWithF(".") Then Return "資料夾名不能以小數點結尾！"
            '檢查特殊字元
            Dim CharactCheck As String = New ValidateExcept(Path.GetInvalidFileNameChars() & If(UseMinecraftCharCheck, "!;", ""), "資料夾名不可包含 % 字元！").Validate(Str)
            If CharactCheck <> "" Then Return CharactCheck
            '檢查特殊字串
            Dim InvalidStrCheck As String = New ValidateExceptSame({"CON", "PRN", "AUX", "CLOCK$", "NUL", "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"}, "資料夾名不可為 %！", True).Validate(Str)
            If InvalidStrCheck <> "" Then Return InvalidStrCheck
            '檢查 NTFS 8.3 檔名（#4505）
            If Str.RegexCheck(".{2,}~\d") Then Return "資料夾名不能包含這一特殊格式！"
            '檢查資料夾重名
            Dim Arr As New List(Of String)
            If PathIgnore IsNot Nothing Then
                For Each FolderPath In PathIgnore
                    Arr.Add(PathUtils.GetLastPart(FolderPath))
                Next
            End If
            Dim SameNameCheck = New ValidateExceptSame(Arr, "不可與現有資料夾重名！", IgnoreCase).Validate(Str)
            If Not SameNameCheck = "" Then Return SameNameCheck
            Return ""
        Catch ex As Exception
            Logger.Warn(ex, "檢查資料夾名出錯")
            Return "錯誤：" & ex.Message
        End Try
    End Function
End Class

''' <summary>
''' 對檔名的粗略的特化檢測。
''' </summary>
Public Class ValidateFileName
    Inherits Validate
    Public Property Name As String
    Public Property UseMinecraftCharCheck As Boolean = True
    Public Property IgnoreCase As Boolean = True
    Public Property ParentFolder As String = Nothing
    Public Property RequireParentFolderExists = True
    Public Sub New()
    End Sub
    Public Sub New(Name As String, Optional UseMinecraftCharCheck As Boolean = True, Optional IgnoreCase As Boolean = True)
        Me.Name = Name
        Me.IgnoreCase = IgnoreCase
        Me.UseMinecraftCharCheck = UseMinecraftCharCheck
    End Sub
    Public Overrides Function Validate(Str As String) As String
        Try
            '檢查是否為空
            Dim LengthCheck As String = New ValidateNullOrWhiteSpace().Validate(Str)
            If Not LengthCheck = "" Then Return LengthCheck
            '檢查空格
            If Str.StartsWithF(" ") Then Return "檔名不能以空格開頭！"
            If Str.EndsWithF(" ") Then Return "檔名不能以空格結尾！"
            '檢查長度
            LengthCheck = New ValidateLength(1, 253).Validate(Str & If(ParentFolder, ""))
            If LengthCheck <> "" Then Return LengthCheck
            '檢查尾部小數點
            If Str.EndsWithF(".") Then Return "檔名不能以小數點結尾！"
            '檢查特殊字元
            Dim CharactCheck As String = New ValidateExcept(Path.GetInvalidFileNameChars() & If(UseMinecraftCharCheck, "!;", ""), "檔名不可包含 % 字元！").Validate(Str)
            If CharactCheck <> "" Then Return CharactCheck
            '檢查特殊字串
            Dim InvalidStrCheck As String = New ValidateExceptSame({"CON", "PRN", "AUX", "CLOCK$", "NUL", "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"}, "檔名不可為 %！", True).Validate(Str)
            If InvalidStrCheck <> "" Then Return InvalidStrCheck
            '檢查 NTFS 8.3 檔名（#4505）
            If Str.RegexCheck(".{2,}~\d") Then Return "檔名不能包含這一特殊格式！"
            '檢查檔案重名
            If ParentFolder IsNot Nothing Then
                Dim DirInfo = DirectoryUtils.GetInfo(ParentFolder)
                If DirInfo.Exists Then
                    Dim SameNameCheck = New ValidateExceptSame(DirInfo.EnumerateFiles("*").Select(Function(f) f.Name),
                                                               "不可與現有檔案重名！", IgnoreCase).Validate(Str)
                    If Not SameNameCheck = "" Then Return SameNameCheck
                Else
                    If RequireParentFolderExists Then Return $"父資料夾不存在：{ParentFolder}"
                End If
            End If
            Return ""
        Catch ex As Exception
            Logger.Warn(ex, "檢查檔名出錯")
            Return "錯誤：" & ex.Message
        End Try
    End Function
End Class

''' <summary>
''' 要求輸入一個可用的資料夾路徑。
''' </summary>
Public Class ValidateFolderPath
    Inherits Validate
    Public Property UseMinecraftCharCheck As Boolean = True
    Public Sub New()
    End Sub
    Public Sub New(UseMinecraftCharCheck As Boolean)
        Me.UseMinecraftCharCheck = UseMinecraftCharCheck
    End Sub
    Public Overrides Function Validate(Str As String) As String
        '去除尾部斜線，統一為 \
        Str = Str.Replace("/", "\")
        If Not Str.TrimEnd("\").EndsWithF(":") Then Str = Str.TrimEnd("\")
        '檢查是否為空
        Dim LengthCheck As String = New ValidateNullOrWhiteSpace().Validate(Str)
        If LengthCheck <> "" Then Return LengthCheck
        '檢查長度
        LengthCheck = New ValidateLength(1, 254).Validate(Str)
        If LengthCheck <> "" Then Return LengthCheck
        '檢查開頭
        If Str.StartsWithF("\\Mac\") Then GoTo Fin
        For Each Drive In Environment.GetLogicalDrives().Where(Function(p) DirectoryUtils.Exists(p))
            Dim DriveName As String = Drive.Upper.First & ":\"
            If Str.Upper = DriveName Then Return ""
            If Str.StartsWithF(DriveName, True) Then GoTo Fin
        Next
        Return "資料夾路徑頭存在錯誤！"
Fin:
        '對首層以外的路徑檢查
        For i = If(Str.StartsWithF("\\Mac\"), 2, 1) To Str.Split("\").Count - 1
            Dim SubStr As String = Str.Split("\")(i)
            '檢查是否為空
            Dim SubLengthCheck As String = New ValidateNullOrWhiteSpace().Validate(SubStr)
            If Not SubLengthCheck = "" Then Return "資料夾路徑存在錯誤！"
            '檢查特殊字元
            Dim CharactCheck As String = New ValidateExcept(Path.GetInvalidFileNameChars() & If(UseMinecraftCharCheck, "!;", ""), "路徑中存在無效字元！").Validate(SubStr)
            If Not CharactCheck = "" Then Return CharactCheck
            '檢查頭部空格
            If SubStr.StartsWithF(" ") Then Return "資料夾名不能以空格開頭！"
            If SubStr.EndsWithF(" ") Then Return "資料夾名不能以空格結尾！"
            '檢查尾部小數點
            If SubStr.EndsWithF(".") Then Return "資料夾名不能以小數點結尾！"
            '檢查特殊字串
            Dim InvalidStrCheck As String = New ValidateExceptSame({"CON", "PRN", "AUX", "CLOCK$", "NUL", "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"}, "資料夾名不可為 %！").Validate(SubStr)
            If Not InvalidStrCheck = "" Then Return InvalidStrCheck
            '檢查 NTFS 8.3 檔名（#4505）
            If Str.RegexCheck(".{2,}~\d") Then Return "資料夾名不能包含這一特殊格式！"
        Next
        Return ""
    End Function
End Class

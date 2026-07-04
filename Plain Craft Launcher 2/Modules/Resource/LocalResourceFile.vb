''' <summary>
''' 本地的社群資原始檔。
''' </summary>
Public Class LocalResourceFile

#Region "檔案資訊"

    ''' <summary>
    ''' 該檔案的檔案資訊。
    ''' </summary>
    Public ReadOnly File As FileInfo
    Public Sub New(FileInfo As FileInfo)
        Me.File = FileInfo
    End Sub
    Public Sub New(FullName As String)
        Me.New(FileUtils.GetInfo(FullName))
    End Sub

    ''' <summary>
    ''' 該檔案是否沒有被停用。
    ''' </summary>
    Public ReadOnly Property IsEnabled As Boolean
        Get
            Return {".jar", ".zip", ".litemod"}.Contains(File.Extension.Lower)
        End Get
    End Property
    ''' <summary>
    ''' 假若該資源未被停用時，檔案的檔名。
    ''' </summary>
    Public ReadOnly Property EnabledName As String
        Get
            Return File.Name.Replace(".disabled", "").Replace(".old", "")
        End Get
    End Property
    ''' <summary>
    ''' 假若該資源未被停用時，檔案的完整路徑。
    ''' </summary>
    Public ReadOnly Property EnabledFullName As String
        Get
            Return $"{File.DirectoryName}\{EnabledName}"
        End Get
    End Property

#End Region

#Region "資訊項"

    ''' <summary>
    ''' 在初始化結束之後，任何資訊被後續更新時觸發此事件。
    ''' </summary>
    Public Event OnUpdate(sender As LocalResourceFile)

    ''' <summary>
    ''' 可讀名稱。
    ''' 可能為無擴充套件的檔名，但不會是 Nothing。
    ''' </summary>
    Public Property Display As String
        Get
            If _Display Is Nothing Then _Display = ProjectVersion?.Display
            If _Display Is Nothing Then _Display = PathUtils.GetFileNameWithoutExtension(File.FullName)
            Return _Display
        End Get
        Set(value As String)
            If _Display Is Nothing AndAlso value IsNot Nothing AndAlso Not value.Contains("modname") AndAlso
               value.Lower <> "name" AndAlso value.Count > 1 AndAlso Val(value).ToString <> value Then
                _Display = value
            End If
        End Set
    End Property
    Private _Display As String = Nothing

    ''' <summary>
    ''' Mod 的描述資訊。
    ''' 可能為 Nothing。
    ''' </summary>
    Public Property Description As String
        Get
            Return _Description
        End Get
        Set(value As String)
            If _Description Is Nothing AndAlso value IsNot Nothing AndAlso value.Count > 2 Then
                _Description = value.ToString.Trim(vbLf)
                '最佳化顯示：若以 [a-zA-Z0-9] 結尾，加上小數點句號
                If _Description.Lower.LastIndexOfAny("qwertyuiopasdfghjklzxcvbnm0123456789") = _Description.Count - 1 Then _Description += "."
            End If
        End Set
    End Property
    Private _Description As String = Nothing

    ''' <summary>
    ''' Mod 的版本。
    ''' 不保證符合版本格式規範，且可能為 Nothing。
    ''' </summary>
    Public Property Version As String
        Get
            If _Version Is Nothing Then _Version = ProjectVersion?.Version
            Return _Version
        End Get
        Set(value As String)
            If _Version IsNot Nothing AndAlso _Version.RegexCheck("[0-9.\-]+") Then Return
            If value IsNot Nothing AndAlso value.ContainsIgnoreCase("version") Then value = "version" '需要修改的標識
            _Version = value
        End Set
    End Property
    Public _Version As String = Nothing

#End Region

#Region "從 JAR 獲取資訊"

    ''' <summary>
    ''' 從 JAR 檔案中獲取 Mod 資訊。
    ''' </summary>
    Public Sub LoadMetadataFromJar()
        Static IsLoaded As Boolean = False
        If IsLoaded Then Return
        IsLoaded = True
        Dim Jar As ZipArchive = Nothing
        Try
            '基礎可用性檢查
            If Not FileUtils.Exists(File.FullName) Then Throw New FileNotFoundException("未找到 Mod 檔案（" & File.FullName & "）")
            '開啟 Jar 檔案
            Jar = FileUtils.OpenZip(File.FullName)
            '資訊獲取
            LoadMetadataFromJar(Jar)
        Catch ex As UnauthorizedAccessException
            Logger.Warn(ex, $"Mod 檔案由於無許可權無法開啟（{File.FullName}）")
        Catch ex As Exception
            Logger.Warn(ex, $"Mod 檔案無法開啟（{File.FullName}）")
        Finally
            If Jar IsNot Nothing Then Jar.Dispose()
        End Try
    End Sub
    Private Sub LoadMetadataFromJar(Jar As ZipArchive)

#Region "嘗試使用 mcmod.info"
        Try
            '獲取資訊檔案
            Dim InfoEntry As ZipArchiveEntry = Jar.GetEntry("mcmod.info")
            Dim InfoString As String = Nothing
            If InfoEntry IsNot Nothing Then
                InfoString = InfoEntry.Open().ReadString()
                If InfoString.Length < 15 Then InfoString = Nothing
            End If
            If InfoString Is Nothing Then Exit Try
            '獲取可用 Json 項
            Dim InfoObject As JObject
            Dim JsonObject = GetJson(InfoString)
            If JsonObject.Type = JTokenType.Array Then
                InfoObject = JsonObject(0)
            Else
                InfoObject = JsonObject("modList")(0)
            End If
            '從檔案中獲取 Mod 資訊項
            Display = InfoObject("name")
            Description = InfoObject("description")
            Version = InfoObject("version")
        Catch ex As Exception
            Logger.Warn(ex, $"讀取 mcmod.info 時出現未知錯誤（{File.FullName}）")
        End Try
#End Region
#Region "嘗試使用 fabric.mod.json"
        Try
            '獲取 fabric.mod.json 檔案
            Dim FabricEntry As ZipArchiveEntry = Jar.GetEntry("fabric.mod.json")
            Dim FabricText As String = Nothing
            If FabricEntry IsNot Nothing Then
                FabricText = FabricEntry.Open().ReadString(Encoding.UTF8)
                If Not FabricText.Contains("schemaVersion") Then FabricText = Nothing
            End If
            If FabricText Is Nothing Then Exit Try
            Dim FabricObject As JObject = GetJson(FabricText)
GotFabric:
            '從檔案中獲取 Mod 資訊項
            If FabricObject.ContainsKey("name") Then Display = FabricObject("name")
            If FabricObject.ContainsKey("version") Then Version = FabricObject("version")
            If FabricObject.ContainsKey("description") Then Description = FabricObject("description")
            '載入成功
            GoTo Finished
        Catch ex As Exception
            Logger.Warn(ex, $"讀取 fabric.mod.json 時出現未知錯誤（{File.FullName}）")
        End Try
#End Region
#Region "嘗試使用 mods.toml"
        Try
            '獲取 mods.toml 檔案
            Dim TomlEntry As ZipArchiveEntry = Jar.GetEntry("META-INF/mods.toml")
            Dim TomlText As String = Nothing
            If TomlEntry IsNot Nothing Then
                TomlText = TomlEntry.Open().ReadString()
                If TomlText.Length < 15 Then TomlText = Nothing
            End If
            If TomlText Is Nothing Then Exit Try
            '檔案標準化：統一換行符為 vbLf，去除註釋、頭尾的空格、空行
            Dim Lines As New List(Of String)
            For Each Line In TomlText.SplitLines(True)
                If Line.StartsWithF("#") Then '去除註釋
                    Continue For
                ElseIf Line.Contains("#") Then
                    Line = Line.Substring(0, Line.IndexOfF("#"))
                End If
                Line = Line.Trim(New Char() {" "c, "	"c, "　"c}) '去除頭尾的空格
                If Line.Any Then Lines.Add(Line) '去除空行
            Next
            '讀取檔案資料
            Dim TomlData As New List(Of KeyValuePair(Of String, Dictionary(Of String, Object))) From {New KeyValuePair(Of String, Dictionary(Of String, Object))("", New Dictionary(Of String, Object))}
            For i = 0 To Lines.Count - 1
                Dim Line As String = Lines(i)
                If Line.StartsWithF("[") AndAlso Line.EndsWithF("]") Then
                    '段落標記
                    Dim Header = Line.Trim("[]".ToCharArray)
                    TomlData.Add(New KeyValuePair(Of String, Dictionary(Of String, Object))(Header, New Dictionary(Of String, Object)))
                ElseIf Line.Contains("=") Then
                    '欄位標記
                    Dim Key As String = Line.Substring(0, Line.IndexOfF("=")).TrimEnd(New Char() {" "c, "	"c, "　"c})
                    Dim RawValue As String = Line.Substring(Line.IndexOfF("=") + 1).TrimStart(New Char() {" "c, "	"c, "　"c})
                    Dim Value As Object
                    If RawValue.StartsWithF("""") AndAlso RawValue.EndsWithF("""") Then
                        '單行字串
                        Value = RawValue.Trim("""")
                    ElseIf RawValue.StartsWithF("'''") Then
                        '多行字串
                        Dim ValueLines As New List(Of String) From {RawValue.TrimStart("'")}
                        If ValueLines(0).EndsWithF("'''") Then '把多行字串按單行寫法寫的錯誤處理（#2732）
                            ValueLines(0) = ValueLines(0).TrimEnd("'")
                        Else
                            Do Until i >= Lines.Count - 1
                                i += 1
                                Dim ValueLine As String = Lines(i)
                                If ValueLine.EndsWithF("'''") Then
                                    ValueLines.Add(ValueLine.TrimEnd("'"))
                                    Exit Do
                                Else
                                    ValueLines.Add(ValueLine)
                                End If
                            Loop
                        End If
                        Value = ValueLines.Join(vbLf).Trim(vbLf).ReplaceLineEndings(vbCrLf)
                    ElseIf RawValue.Lower = "true" OrElse RawValue.Lower = "false" Then
                        '布林型
                        Value = (RawValue.Lower = "true")
                    ElseIf Val(RawValue).ToString = RawValue Then
                        '數字型
                        Value = Val(RawValue)
                    Else
                        '不知道是個啥玩意兒，直接儲存
                        Value = RawValue
                    End If
                    TomlData.Last.Value(Key) = Value
                Else
                    '不知道是個啥玩意兒
                    Exit Try
                End If
            Next
            '從檔案資料中獲取資訊
            Dim ModEntry As Dictionary(Of String, Object) = Nothing
            For Each TomlSubData In TomlData
                If TomlSubData.Key = "mods" Then
                    ModEntry = TomlSubData.Value
                    Exit For
                End If
            Next
            If ModEntry Is Nothing OrElse Not ModEntry.ContainsKey("modId") Then Exit Try
            If ModEntry.ContainsKey("displayName") Then Display = ModEntry("displayName")
            If ModEntry.ContainsKey("description") Then Description = ModEntry("description")
            If ModEntry.ContainsKey("version") Then Version = ModEntry("version")
            '載入成功
            GoTo Finished
        Catch ex As Exception
            Logger.Warn(ex, $"讀取 mods.toml 時出現未知錯誤（{File.FullName}）")
        End Try
#End Region
#Region "嘗試使用 fml_cache_annotation.json"
        Try
            '獲取 fml_cache_annotation.json 檔案
            Dim FmlEntry As ZipArchiveEntry = Jar.GetEntry("META-INF/fml_cache_annotation.json")
            Dim FmlText As String = Nothing
            If FmlEntry IsNot Nothing Then
                FmlText = FmlEntry.Open().ReadString(Encoding.UTF8)
                If Not FmlText.Contains("Lnet/minecraftforge/fml/common/Mod;") Then FmlText = Nothing
            End If
            If FmlText Is Nothing Then Exit Try
            Dim FmlJson As JObject = GetJson(FmlText)
            '獲取可用 Json 項
            Dim FmlObject As JObject = Nothing
            For Each ModFilePair In FmlJson
                Dim ModFileAnnos As JArray = ModFilePair.Value("annotations")
                If ModFileAnnos IsNot Nothing Then
                    '先獲取 Mod
                    For Each ModFileAnno In ModFileAnnos
                        Dim Name As String = If(ModFileAnno("name"), "")
                        If Name = "Lnet/minecraftforge/fml/common/Mod;" Then
                            FmlObject = ModFileAnno("values")
                            GoTo Got
                        End If
                    Next
                End If
            Next
            Exit Try
Got:
            '從檔案中獲取 Mod 資訊項
            If FmlObject.ContainsKey("name") Then Display = FmlObject("name")("value")
            If FmlObject.ContainsKey("version") Then Version = FmlObject("version")("value")
            '載入成功
            GoTo Finished
        Catch ex As Exception
            Logger.Warn(ex, $"讀取 fml_cache_annotation.json 時出現未知錯誤（{File.FullName}）")
        End Try
#End Region
        Return '沒能成功獲取任何資訊

Finished:
#Region "將 Version 代號轉換為 META-INF 中的版本"
        If _Version = "version" Then
            Try
                Dim MetaEntry As ZipArchiveEntry = Jar.GetEntry("META-INF/MANIFEST.MF")
                If MetaEntry IsNot Nothing Then
                    Dim MetaString As String = MetaEntry.Open().ReadString().Replace(" :", ":").Replace(": ", ":")
                    If MetaString.Contains("Implementation-Version:") Then
                        MetaString = MetaString.Substring(MetaString.IndexOfF("Implementation-Version:") + "Implementation-Version:".Count)
                        MetaString = MetaString.Substring(0, MetaString.IndexOfAny(vbCrLf.ToCharArray)).Trim
                        Version = MetaString
                    End If
                End If
            Catch ex As Exception
                Logger.Warn($"獲取 META-INF 中的版本資訊失敗（{File.FullName}）")
                Version = Nothing
            End Try
        End If
        If _Version IsNot Nothing AndAlso Not (_Version.Contains(".") OrElse _Version.Contains("-")) Then Version = Nothing
#End Region
        RaiseEvent OnUpdate(Me)

    End Sub

#End Region

#Region "網路資訊"

    ''' <summary>
    ''' 該 Mod 關聯的網路專案。
    ''' </summary>
    Public Property Project As ResourceProject
        Get
            Return _Project
        End Get
        Set(value As ResourceProject)
            _Project = value
            RaiseEvent OnUpdate(Me)
        End Set
    End Property
    Private _Project As ResourceProject

    ''' <summary>
    ''' 本地檔案對應的聯網檔案資訊。
    ''' </summary>
    Public ProjectVersion As ResourceVersion

    ''' <summary>
    ''' 該 Mod 對應的聯網最新版本。
    ''' </summary>
    Public Property UpdateFile As ResourceVersion
        Get
            Return _UpdateFile
        End Get
        Set(value As ResourceVersion)
            _UpdateFile = value
            RaiseEvent OnUpdate(Me)
        End Set
    End Property
    Private _UpdateFile As ResourceVersion

    ''' <summary>
    ''' 該 Mod 的更新日誌網址。
    ''' </summary>
    Public ChangelogUrls As New List(Of String)
    ''' <summary>
    ''' 所有網路資訊是否已成功載入。
    ''' </summary>
    Public OnlineDataLoaded As Boolean = False

    ''' <summary>
    ''' 將網路資訊儲存為 JSON。
    ''' </summary>
    Public Function ToJson() As JObject
        Dim Json As New JObject
        If Project IsNot Nothing Then Json.Add("Project", Project.ToJson())
        Json.Add("ChangelogUrls", New JArray(ChangelogUrls))
        Json.Add("OnlineDataLoaded", OnlineDataLoaded)
        If ProjectVersion IsNot Nothing Then Json.Add("Version", ProjectVersion.ToCacheJson())
        If UpdateFile IsNot Nothing Then Json.Add("UpdateFile", UpdateFile.ToCacheJson())
        Return Json
    End Function
    ''' <summary>
    ''' 從 JSON 中讀取網路資訊。
    ''' </summary>
    Public Sub FromJson(Json As JObject)
        OnlineDataLoaded = Json("OnlineDataLoaded")
        If Json.ContainsKey("Project") Then Project = New ResourceProject(Json("Project"))
        If Json.ContainsKey("ChangelogUrls") Then ChangelogUrls = Json("ChangelogUrls").ToObject(Of List(Of String))
        If Json.ContainsKey("Version") Then ProjectVersion = ResourceVersion.FromCacheJson(Json("Version"))
        If Json.ContainsKey("UpdateFile") Then UpdateFile = ResourceVersion.FromCacheJson(Json("UpdateFile"))
    End Sub

    ''' <summary>
    ''' 該檔案是否可以更新。
    ''' </summary>
    Public ReadOnly Property HasUpdate As Boolean
        Get
            Return Not Settings.Get(Of Boolean)("UiHiddenFunctionModUpdate") AndAlso Not Settings.Get(Of Boolean)("VersionAdvanceDisableModUpdate", Instance:=PageInstanceLeft.Instance) AndAlso UpdateFile IsNot Nothing
        End Get
    End Property

    ''' <summary>
    ''' 獲取用於 CurseForge 資訊獲取的 Hash 值（MurmurHash2）。
    ''' </summary>
    Public ReadOnly Property CurseForgeHash As UInteger
        Get
            If _CurseForgeHash Is Nothing Then
                '讀取快取
                Dim CacheKey As String = $"{EnabledFullName}-{File.LastWriteTime.ToLongTimeString}-{File.Length}-C".GetStableHashCode()
                Dim Cached As String = ReadIni(PathTemp & "Cache\ModHash.ini", CacheKey)
                If Cached <> "" AndAlso Cached.RegexCheck("^\d+$") Then '#5062
                    _CurseForgeHash = Cached
                    Return _CurseForgeHash
                End If
                '讀取檔案
                Dim data As New List(Of Byte)
                For Each b As Byte In FileUtils.ReadAsBytes(File.FullName)
                    If b = 9 OrElse b = 10 OrElse b = 13 OrElse b = 32 Then Continue For
                    data.Add(b)
                Next
                '計算 MurmurHash2
                Dim length As Integer = data.Count
                Dim h As UInteger = 1 Xor length '1 是種子
                Dim i As Integer
                For i = 0 To length - 4 Step 4
                    Dim k As UInteger = data(i) Or CUInt(data(i + 1)) << 8 Or CUInt(data(i + 2)) << 16 Or CUInt(data(i + 3)) << 24
                    k = (k * &H5BD1E995L) And &HFFFFFFFFL
                    k = k Xor (k >> 24)
                    k = (k * &H5BD1E995L) And &HFFFFFFFFL
                    h = (h * &H5BD1E995L) And &HFFFFFFFFL
                    h = h Xor k
                Next
                Select Case length - i
                    Case 3
                        h = h Xor (data(i) Or CUInt(data(i + 1)) << 8)
                        h = h Xor (CUInt(data(i + 2)) << 16)
                        h = (h * &H5BD1E995L) And &HFFFFFFFFL
                    Case 2
                        h = h Xor (data(i) Or CUInt(data(i + 1)) << 8)
                        h = (h * &H5BD1E995L) And &HFFFFFFFFL
                    Case 1
                        h = h Xor data(i)
                        h = (h * &H5BD1E995L) And &HFFFFFFFFL
                End Select
                h = h Xor (h >> 13)
                h = (h * &H5BD1E995L) And &HFFFFFFFFL
                h = h Xor (h >> 15)
                _CurseForgeHash = h
                '寫入快取
                WriteIni(PathTemp & "Cache\ModHash.ini", CacheKey, h.ToString)
            End If
            Return _CurseForgeHash
        End Get
    End Property
    Private _CurseForgeHash As UInteger?

    ''' <summary>
    ''' 獲取用於 Modrinth 資訊獲取的 Hash 值（SHA1）。
    ''' </summary>
    Public ReadOnly Property ModrinthHash As String
        Get
            If _ModrinthHash Is Nothing Then
                '讀取快取
                Dim CacheKey As String = $"{EnabledFullName}-{File.LastWriteTime.ToLongTimeString}-{File.Length}-M".GetStableHashCode()
                Dim Cached As String = ReadIni(PathTemp & "Cache\ModHash.ini", CacheKey)
                If Cached <> "" Then
                    _ModrinthHash = Cached
                    Return _ModrinthHash
                End If
                '計算 SHA1
                _ModrinthHash = CryptographyUtils.ComputeFileHash(File.FullName, CryptographyUtils.HashMethod.Sha1)
                '寫入快取
                WriteIni(PathTemp & "Cache\ModHash.ini", CacheKey, _ModrinthHash)
            End If
            Return _ModrinthHash
        End Get
    End Property
    Private _ModrinthHash As String

#End Region

#Region "API"

    Public Overrides Function ToString() As String
        Return File.FullName
    End Function
    Public Overrides Function Equals(obj As Object) As Boolean
        Dim Target = TryCast(obj, LocalResourceFile)
        Return Target IsNot Nothing AndAlso File.FullName = Target.File.FullName
    End Function

#End Region

End Class

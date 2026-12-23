namespace Liangwengu

open System
open System.IO
open System.Net.Http
open System.Reflection

module PricingFetcher =

    /// 远程 pricing.json 的 raw URL（GitHub raw 直出 JSON）
    let private remoteUrl =
        "https://raw.githubusercontent.com/Suvern/liangwengu/master/pricing.json"

    /// APPDATA 缓存路径：%APPDATA%\liangwengu\pricing.json
    let private localCachePath =
        let appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        Path.Combine(appData, "liangwengu", "pricing.json")

    /// 单例 HttpClient（避免 socket 耗尽，不带任何认证头）
    let private http = lazy new HttpClient(Timeout = TimeSpan.FromSeconds 10.0)

    /// 内嵌资源名（fsproj 中 LogicalName 固定）
    let private resourceName = "liangwengu.pricing.json"

    // ---- bundled ----

    let loadBundled () : PricingSnapshot =
        let asm = Assembly.GetExecutingAssembly()
        use stream = asm.GetManifestResourceStream(resourceName)

        if isNull stream then
            failwith $"embedded resource not found: %s{resourceName}"

        use reader = new StreamReader(stream)
        let json = reader.ReadToEnd()

        match PricingSchema.parse json with
        | Ok s -> s
        | Error e -> failwith $"bundled pricing.json failed to parse: %s{e}"

    // ---- APPDATA 本地缓存 ----

    let loadLocalCacheWithTime () : (PricingSnapshot * DateTimeOffset) option =
        try
            if File.Exists(localCachePath) then
                let json = File.ReadAllText(localCachePath)

                let lastWrite =
                    DateTimeOffset(File.GetLastWriteTimeUtc(localCachePath), TimeSpan.Zero)

                PricingSchema.tryParse json |> Option.map (fun s -> s, lastWrite)
            else
                None
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Loading local pricing cache failed: {ex}")
            None

    let loadLocalCache () : PricingSnapshot option =
        loadLocalCacheWithTime () |> Option.map fst

    let saveLocalCache (snap: PricingSnapshot) : unit =
        try
            let dir = Path.GetDirectoryName(localCachePath)

            if not (Directory.Exists(dir)) then
                Directory.CreateDirectory(dir) |> ignore

            let tempPath = $"{localCachePath}.tmp"
            File.WriteAllText(tempPath, PricingSchema.serialize snap)
            File.Move(tempPath, localCachePath, overwrite = true)
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Saving local pricing cache failed: {ex}")

    // ---- 远程拉取 ----

    let tryFetchRemote () : PricingSnapshot option Async =
        async {
            try
                let! resp = http.Value.GetAsync(remoteUrl) |> Async.AwaitTask

                if not resp.IsSuccessStatusCode then
                    Console.Error.WriteLine(
                        $"[{DateTimeOffset.Now:O}] Remote pricing returned HTTP {int resp.StatusCode}"
                    )

                    return None
                else
                    let! json = resp.Content.ReadAsStringAsync() |> Async.AwaitTask
                    return PricingSchema.tryParse json
            with ex ->
                Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Fetching remote pricing failed: {ex}")
                return None
        }

    // ---- 启动加载（bundled → APPDATA → 异步远程）----

    let loadInitialWithMeta () : PricingSnapshot * PricingSource * DateTimeOffset option =
        let bundled = loadBundled ()

        match loadLocalCacheWithTime () with
        | Some(cached, savedAt) -> cached, LocalCache, Some savedAt
        | None -> bundled, Bundled, None

    let loadInitial () : PricingSnapshot =
        let snap, _, _ = loadInitialWithMeta ()
        snap

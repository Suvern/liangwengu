namespace Liangwengu

open System
open System.IO
open System.Text.Json

type AppSettings = { SwitchNotifyEnabled: bool }

module SettingsStore =

    let defaults: AppSettings = { SwitchNotifyEnabled = false }

    let private jsonOptions =
        JsonSerializerOptions(PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true)

    let defaultPath () : string =
        let appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        Path.Combine(appData, "liangwengu", "settings.json")

    let loadFrom (path: string) : AppSettings =
        try
            if not (File.Exists(path)) then
                defaults
            else
                let json = File.ReadAllText(path)
                let parsed = JsonSerializer.Deserialize<AppSettings>(json, jsonOptions)

                if obj.ReferenceEquals(parsed, null) then
                    defaults
                else
                    parsed
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Loading settings failed, using defaults: {ex.Message}")
            defaults

    let saveTo (path: string) (settings: AppSettings) : Result<unit, string> =
        try
            let dir = Path.GetDirectoryName(path)

            if not (String.IsNullOrEmpty(dir)) && not (Directory.Exists(dir)) then
                Directory.CreateDirectory(dir) |> ignore

            let tempPath = $"{path}.tmp"
            let json = JsonSerializer.Serialize(settings, jsonOptions)
            File.WriteAllText(tempPath, json)
            File.Move(tempPath, path, overwrite = true)
            Ok()
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Saving settings failed: {ex.Message}")
            Error ex.Message

    let load () = loadFrom (defaultPath ())
    let save settings = saveTo (defaultPath ()) settings

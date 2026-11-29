using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// Configuração fixa do launcher (de onde baixar, o que abrir).
/// Os padrões já apontam para o Victory-NVIDIA e para o repositório do Launcher do Rafa.
/// Um "launcher.json" ao lado do .exe sobrescreve qualquer campo.
/// </summary>
public sealed class Config
{
    // ---- Victory NVIDIA (origem oficial)
    public string Owner { get; set; } = "trustno1-coder";
    public string Repo { get; set; } = "VIctory-NVIDIA";

    /// <summary>Parte do nome do arquivo da release. Vazio = "victory.exe"; se não houver, primeiro .exe/.zip.</summary>
    public string AssetName { get; set; } = "victory.exe";

    /// <summary>Se a release for .zip: qual .exe de dentro dele é o principal. Vazio = o primeiro.</summary>
    public string ExeName { get; set; } = "";

    /// <summary>O que o botão JOGAR abre, relativo à pasta do jogo. Vazio = o arquivo baixado.</summary>
    public string LaunchExe { get; set; } = "";

    // ---- Comunidade
    /// <summary>Convite do Discord da comunidade (botão na barra de cima e nos erros).</summary>
    public string DiscordInvite { get; set; } = "https://discord.gg/XYz2nQbBRT";

    /// <summary>
    /// Webhook do canal de erros no Discord (ErrorReports). Vazio = não manda nada. Se alguém abusar dele, apague o
    /// webhook no Discord, crie outro e troque aqui: a próxima versão do launcher já usa o novo.
    /// </summary>
    public string ErrorWebhook { get; set; } =
        "https://discord.com/api/webhooks/1576711974933233837/ZGOA1AHrBCtb3PWTV19gZAVfQgnaunfo66U0ssdJB02BmkEj3vKBWGWVTypbNQifLhN1";

    /// <summary>
    /// O contador de online (servidor-online/online.py na VPS), ex.: "https://online.seudominio.com". Vazio = não conta
    /// nem mostra. Com ele, o launcher também fica perto do relógio enquanto o jogo roda, para contar quem está jogando.
    /// </summary>
    public string OnlineUrl { get; set; } = "https://automate-online.hr91bv.easypanel.host";

    // ---- Repositório do Launcher do Rafa (atualização do próprio launcher + backup do Victory)
    public string LauncherOwner { get; set; } = "RParagon";
    public string LauncherRepo { get; set; } = "Launcher-do-rafa";

    /// <summary>Prefixo das tags de release do launcher (ex.: launcher-v3.0.1).</summary>
    public string LauncherTagPrefix { get; set; } = "launcher-v";

    /// <summary>Prefixo das tags de backup do Victory (ex.: victory-v2026.11.28.01).</summary>
    public string MirrorTagPrefix { get; set; } = "victory-";

    /// <summary>false = não procura nova versão do launcher ao abrir.</summary>
    public bool SelfUpdate { get; set; } = true;

    // ---- RAZDA4A XEN (placas AMD): não tem releases, a versão pronta é o branch main
    public string AmdOwner { get; set; } = "crossducking";
    public string AmdRepo { get; set; } = "RAZDA4A-XEN";
    public string AmdBranch { get; set; } = "main";
    /// <summary>Prefixo das tags de backup do XEN no repositório do launcher (ex.: xen-30db75c).</summary>
    public string XenMirrorTagPrefix { get; set; } = "xen-";

    // ---- sixmoon: releases do repositório oficial, um zip com o sixmoon.exe
    public string SixmoonOwner { get; set; } = "srmooon";
    public string SixmoonRepo { get; set; } = "sixmoon";
    /// <summary>Parte do nome do zip da release (ex.: sixmoon-0.1.7-windows.zip).</summary>
    public string SixmoonAssetName { get; set; } = "windows.zip";
    /// <summary>Prefixo das tags de backup do sixmoon no repositório do launcher (ex.: sixmoon-v0.1.7).</summary>
    public string SixmoonMirrorTagPrefix { get; set; } = "sixmoon-";

    // ---- cool_fox: releases do repositório oficial, um zip com o victory.exe e os scripts dos perfis
    public string CoolFoxOwner { get; set; } = "DoubleGhosty";
    public string CoolFoxRepo { get; set; } = "cool_fox";
    public string CoolFoxAssetName { get; set; } = "cool_fox-windows-x64.zip";
    /// <summary>Prefixo das tags de backup do cool_fox no repositório do launcher (ex.: coolfox-v2026.11.29.02).</summary>
    public string CoolFoxMirrorTagPrefix { get; set; } = "coolfox-";

    // ---- Pasta do jogo
    /// <summary>Arquivos que identificam a pasta do build (o seu próprio dump).</summary>
    public List<string> GameExeNames { get; set; } = ["game_scarlett_master.exe"];

    public static Config Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "launcher.json");
        if (!File.Exists(path)) return new Config();
        try
        {
            return JsonSerializer.Deserialize<Config>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            }) ?? new Config();
        }
        catch { return new Config(); }
    }
}

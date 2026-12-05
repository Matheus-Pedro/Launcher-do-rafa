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
    /// O servidor do launcher (servidor-online, na VPS): o contador de online, os relatórios de erro e a conta de
    /// compatibilidade (ErrorReports; o alerta no Discord sai de lá, com o webhook só no servidor). Vazio = nada disso.
    /// Com ele, o launcher também fica perto do relógio enquanto o jogo roda, para contar quem está jogando.
    /// </summary>
    public string OnlineUrl { get; set; } = "https://automate-online.hr91bv.easypanel.host";

    // ---- Repositório do Launcher do Rafa (atualização do próprio launcher + backup do Victory)
    public string LauncherOwner { get; set; } = "RParagon";
    public string LauncherRepo { get; set; } = "Launcher-do-rafa";

    /// <summary>Prefixo das tags de release do launcher (ex.: launcher-v3.0.1).</summary>
    public string LauncherTagPrefix { get; set; } = "launcher-v";
    /// <summary>A versão beta do launcher (o visual novo): releases "launcher-beta-v*", marcadas como pré-lançamento.</summary>
    public string LauncherBetaTagPrefix { get; set; } = "launcher-beta-v";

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

    // ---- Donnie: o port do próprio Launcher do Rafa (o sixmoon 1.1.7 com outro nome), releases "donnie-v<versão>" no
    // repositório dele, um zip com o donnie.exe. O repositório é nosso: não precisa de backup no repositório do launcher.
    public string DonnieOwner { get; set; } = "RParagon";
    public string DonnieRepo { get; set; } = "Donnie";
    /// <summary>Parte do nome do zip da release (ex.: donnie-0.1.0-windows.zip).</summary>
    public string DonnieAssetName { get; set; } = "windows.zip";
    /// <summary>Prefixo das tags das releases do Donnie no repositório dele (ex.: donnie-v0.1.0).</summary>
    public string DonnieTagPrefix { get; set; } = "donnie-";
    /// <summary>Prefixo de um backup do Donnie no repositório do launcher, se um dia tiver (ex.: donnie-v0.1.0).</summary>
    public string DonnieMirrorTagPrefix { get; set; } = "donnie-";
    /// <summary>Donnie AMD: as releases "donnieamd-v&lt;versão&gt;" no mesmo repositório (Donnie.AmdKey).</summary>
    public string DonnieAmdTagPrefix { get; set; } = "donnieamd-";
    public string DonnieAmdMirrorTagPrefix { get; set; } = "donnieamd-";

    // ---- Darner: o VIctory NVIDIA com o nome novo (do trustno1-coder), no espelho do GitHub (a origem é o Codeberg).
    // A release traz um darner.exe só (o launcher aceita também um zip com ele); as tags "-test" ficam de fora.
    public string DarnerOwner { get; set; } = "tyr0nsur";
    public string DarnerRepo { get; set; } = "Darner";
    /// <summary>O arquivo da release (v2026.12.01.02: só o darner.exe, 19 MB).</summary>
    public string DarnerAssetName { get; set; } = "darner.exe";
    /// <summary>Prefixo de um backup do Darner no repositório do launcher, se um dia tiver (ex.: darner-v2026.12.01.02).</summary>
    public string DarnerMirrorTagPrefix { get; set; } = "darner-";

    // ---- cool_fox: releases do repositório oficial, um zip com o victory.exe e os scripts dos perfis
    public string CoolFoxOwner { get; set; } = "DoubleGhosty";
    public string CoolFoxRepo { get; set; } = "cool_fox";
    public string CoolFoxAssetName { get; set; } = "cool_fox-windows-x64.zip";
    /// <summary>Prefixo das tags de backup do cool_fox no repositório do launcher (ex.: coolfox-v2026.11.29.02).</summary>
    public string CoolFoxMirrorTagPrefix { get; set; } = "coolfox-";

    // ---- foxhound: releases do repositório oficial, um zip com o Foxhound.exe (o launcher dele) e o victory.exe
    public string FoxhoundOwner { get; set; } = "readmet3xt-lab";
    public string FoxhoundRepo { get; set; } = "foxhound";
    public string FoxhoundAssetName { get; set; } = "foxhound-windows-x64.zip";
    /// <summary>Prefixo das tags de backup do foxhound no repositório do launcher (ex.: foxhound-v0.8.1).</summary>
    public string FoxhoundMirrorTagPrefix { get; set; } = "foxhound-";

    // ---- VIctory AMD (hoje "jaxe"): releases do repositório oficial, um zip com o jaxe.exe e o launcher dele (jaxe.ps1)
    public string VamdOwner { get; set; } = "eikkapine";
    public string VamdRepo { get; set; } = "jaxe"; // era "victory-amd" (o GitHub ainda redireciona o nome antigo)
    /// <summary>Parte do nome do zip da release (o primeiro .zip que não é o código-fonte, se não achar).</summary>
    /// <summary>
    /// O zip do pacote AMD. Desde a v2026.12.03 a release do jaxe traz dois: jaxe-amd-....zip e jaxe-nvidia-....zip (o jaxe
    /// ganhou uma versão NVIDIA, de outro autor). Com ".zip" o launcher pegava o primeiro da lista, que podia ser o NVIDIA.
    /// "-amd-" acha o jaxe-amd e também o VIctory-AMD-....zip das versões antigas (o código-fonte fica de fora sempre).
    /// </summary>
    public string VamdAssetName { get; set; } = "-amd-";
    /// <summary>Prefixo das tags de backup do VIctory AMD no repositório do launcher (ex.: vamd-v2026.11.30.5).</summary>
    public string VamdMirrorTagPrefix { get; set; } = "vamd-";

    // ---- jaxe NVIDIA: o mesmo repositório e as mesmas releases do jaxe (VIctory AMD), o outro zip (jaxe-nvidia-<tag>.zip,
    // desde a v2026.12.03.1; a parte NVIDIA é do "toto"). O backup também é o mesmo: as releases "vamd-<tag>" aqui
    // guardam os dois zips (o backup-vamd.yml copia todos os arquivos da release).
    /// <summary>Parte do nome do zip NVIDIA da release. Sem ele a versão não serve (nunca cai no zip AMD).</summary>
    public string JaxeNvAssetName { get; set; } = "jaxe-nvidia";

    // ---- ScarlettPort: releases do repositório oficial (um zip com o ScarlettPort.exe e a pasta runtime)
    public string ScarlettOwner { get; set; } = "ZigZagBoi1";
    public string ScarlettRepo { get; set; } = "ScarlettPort";
    public string ScarlettAssetName { get; set; } = "win64.zip";
    /// <summary>Prefixo das tags de backup do ScarlettPort no repositório do launcher (ex.: scarlett-v0.6.0).</summary>
    public string ScarlettMirrorTagPrefix { get; set; } = "scarlett-";

    // ---- Old Wolf (RX 580): o zip deles traz o victory.exe compilado no PC do autor; o build-oldwolf.yml compila do código e publica aqui
    public string OldWolfOwner { get; set; } = "bymsec";
    public string OldWolfRepo { get; set; } = "victory-rx580";
    public string OldWolfAssetName { get; set; } = "oldwolf-win64.zip";
    /// <summary>Prefixo das releases do Old Wolf compiladas pelo launcher (ex.: oldwolf-v0.2.9.1).</summary>
    public string OldWolfMirrorTagPrefix { get; set; } = "oldwolf-";

    // ---- Belobug (VIctory-Belobug-AMD): saiu do GitHub; o build-belobug.yml compila da cópia no git.gtahub.st e publica aqui
    public string BelobugOwner { get; set; } = "Belobug";
    public string BelobugRepo { get; set; } = "VIctory-Belobug-AMD";
    public string BelobugAssetName { get; set; } = "belobug-win64.zip";
    /// <summary>Prefixo das releases do Belobug compiladas pelo launcher (ex.: belobug-v2026.11.26-4eb6cfd).</summary>
    public string BelobugMirrorTagPrefix { get; set; } = "belobug-";

    // ---- larp (gamingwithhomie/larp, o fork da comunidade do larp da CNF): o backup-larp.yml guarda os pacotes completos aqui
    public string LarpOwner { get; set; } = "gamingwithhomie";
    public string LarpRepo { get; set; } = "larp";
    public string LarpAssetName { get; set; } = "windows-nvidia-FULL.zip";
    public string LarpAmdAssetName { get; set; } = "windows-amd-FULL.zip";
    /// <summary>Prefixos dos backups do larp (ex.: larp-v1.1.0 e larpamd-v1.1.0).</summary>
    public string LarpMirrorTagPrefix { get; set; } = "larp-";
    public string LarpAmdMirrorTagPrefix { get; set; } = "larpamd-";

    // ---- SandBar (RTX 30+ com Resizable BAR): o zip deles traz o victory.exe compilado no PC do autor; o build-sandbar.yml compila do código e publica aqui
    public string SandBarOwner { get; set; } = "SandBar-developer";
    public string SandBarRepo { get; set; } = "VIctory-SandBar";
    public string SandBarAssetName { get; set; } = "sandbar-win64.zip";
    /// <summary>Prefixo das releases do SandBar compiladas pelo launcher (ex.: sandbar-v0.3.1).</summary>
    public string SandBarMirrorTagPrefix { get; set; } = "sandbar-";

    // ---- MiniVI (placas de 8 GB, NVIDIA e AMD): eles publicam o MiniVI.exe pronto; o build-minivi.yml compila do código e publica aqui
    public string MiniViOwner { get; set; } = "Androtim";
    public string MiniViRepo { get; set; } = "MiniVI";
    public string MiniViAssetName { get; set; } = "minivi-win64.zip";
    /// <summary>Prefixo das releases do MiniVI compiladas pelo launcher (ex.: minivi-v2026.12.04.10).</summary>
    public string MiniViMirrorTagPrefix { get; set; } = "minivi-";

    // ---- VIctory-Turing (RTX 20, placas de 6 GB, 16 GB de RAM): não tem tags nem releases; o build-turing.yml compila o commit mais novo e publica aqui
    public string TuringOwner { get; set; } = "AirKyzzZ";
    public string TuringRepo { get; set; } = "VIctory-Turing";
    public string TuringAssetName { get; set; } = "turing-win64.zip";
    /// <summary>Prefixo das releases do Turing compiladas pelo launcher (ex.: turing-v2026.12.02-a077160).</summary>
    public string TuringMirrorTagPrefix { get; set; } = "turing-";

    // ---- ReVIctory: não publica o programa pronto; o build-revictory.yml compila e publica aqui
    public string ReVictoryOwner { get; set; } = "ReTerryDavis";
    public string ReVictoryRepo { get; set; } = "ReVIctory";
    public string ReVictoryAssetName { get; set; } = "revictory-win64.zip";
    /// <summary>Prefixo das releases do ReVIctory compiladas pelo launcher (ex.: revictory-v2026.12.01-925ac0a).</summary>
    public string ReVictoryMirrorTagPrefix { get; set; } = "revictory-";

    // ---- Leila: sai como um launcher próprio (leila.exe); o build-leila.yml compila o motor dele e publica aqui
    public string LeilaOwner { get; set; } = "tshadofr";
    public string LeilaRepo { get; set; } = "Leila";
    public string LeilaAssetName { get; set; } = "leila-win64.zip";
    /// <summary>Prefixo das releases do Leila compiladas pelo launcher (ex.: leila-v1.0.0).</summary>
    public string LeilaMirrorTagPrefix { get; set; } = "leila-";

    // ---- Whiplash: sai só como código-fonte (num torrent); o build-whiplash.yml compila e publica aqui
    public string WhipAmdAssetName { get; set; } = "whiplash-amd-win64.zip";
    public string WhipAmdMirrorTagPrefix { get; set; } = "whiplash-amd-";
    public string WhipNvAssetName { get; set; } = "whiplash-nvidia-win64.zip";
    public string WhipNvMirrorTagPrefix { get; set; } = "whiplash-nvidia-";

    // ---- mandy (Leonida Continued): não publica o programa pronto; o build-mandy.yml compila e publica aqui
    public string MandyOwner { get; set; } = "ProjectLeonida";
    public string MandyRepo { get; set; } = "mandy";
    public string MandyAssetName { get; set; } = "mandy-win64.zip";
    /// <summary>Prefixo das releases do mandy compiladas pelo launcher (ex.: mandy-v2026.11.30-eec86d0).</summary>
    public string MandyMirrorTagPrefix { get; set; } = "mandy-";

    // ---- Caixinha de Natal: Pix com o valor que a pessoa escolhe (sem a chave, o botão não aparece). Só a chave Pix
    // (de preferência a aleatória), o nome e a cidade de quem recebe: nada de token do Mercado Pago, que é segredo.
    public string DonationPixKey { get; set; } = "";
    public string DonationName { get; set; } = "";
    public string DonationCity { get; set; } = "";
    /// <summary>Até quando o botão aparece (aaaa-mm-dd); de novembro até esse dia.</summary>
    public string DonationUntil { get; set; } = "2027-01-06";

    // ---- O "alerta de procurado": a tela pedindo uma estrela no GitHub, enquanto tiver mais gente online do que estrelas
    public int StarsGoal { get; set; } = 1000;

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

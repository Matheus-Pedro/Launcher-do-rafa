using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Um port não pode mexer no outro pelas variáveis de ambiente. Victory NVIDIA, cool_fox e RAZDA4A XEN leem todos
/// variáveis VICTORY_* (vêm do mesmo VIctory), o sixmoon lê SIXMOON_*, o Donnie, DONNIE_* e o Darner, DARNER_*. O programa que o launcher abre herda as
/// variáveis do launcher, que herdou as do Windows: uma VICTORY_... que ficou no Windows (outro launcher, um script,
/// alguém que mexeu à mão), ou a VICTORY_HOME/SIXMOON_HOME que o próprio launcher põe para a pasta escolhida em PASTAS,
/// passaria por cima do perfil do cool_fox ou do XEN, ou chegaria no port errado.
///
/// Clean tira as variáveis dos ports que não são do port aberto, antes de o launcher pôr as dele:
///   Victory NVIDIA  fica com as VICTORY_* (o prefixo é dele: quem ligou uma opção no Windows continua com ela)
///   sixmoon         fica com as SIXMOON_* (idem)
///   Donnie          fica com as DONNIE_* (idem; nada das SIXMOON_*, mesmo sendo o sixmoon com outro nome)
///   Darner          fica com as DARNER_* e nada das VICTORY_*: ele copia cada VICTORY_X para a DARNER_X que falta
///                   (renamed.rs), e a VICTORY_HOME do Victory NVIDIA viraria a pasta dele
///   cool_fox, XEN   não ficam com nenhuma: dividem o VICTORY_ com o Victory NVIDIA, então só valem as que o
///                   launcher põe (pastas e o CONFIGURAR) e as do script do perfil
/// </summary>
public static class PortEnv
{
    private static readonly string[] Prefixes = ["VICTORY_", "JAXE_", "SIXMOON_", "DONNIE_", "DARNER_", "XEN_", "COOLFOX_", "LEONIDA_", "SCARLETT_", "WHIPLASH_", "LEILA_", "LARP_"]; // LEILA_: o Leila v2; JAXE_: o VIctory AMD; LEONIDA_: o mandy; SCARLETT_: o ScarlettPort

    public static void Clean(ProcessStartInfo psi, string port)
    {
        Func<string, bool> keep = port switch
        {
            "nvidia" => k => k.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase),
            "sixmoon" => k => k.StartsWith("SIXMOON_", StringComparison.OrdinalIgnoreCase),
            Donnie.Key => k => k.StartsWith("DONNIE_", StringComparison.OrdinalIgnoreCase),
            Darner.Key => k => k.StartsWith("DARNER_", StringComparison.OrdinalIgnoreCase),
            // o ScarlettPort lê SCARLETT_* (e as VICTORY_* antigas quando falta a SCARLETT_: essas saem)
            "scarlett" => k => k.StartsWith("SCARLETT_", StringComparison.OrdinalIgnoreCase),
            _ => _ => false,
        };
        foreach (var name in psi.Environment.Keys.ToList())
            if (Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) && !keep(name))
                psi.Environment.Remove(name);
    }
}

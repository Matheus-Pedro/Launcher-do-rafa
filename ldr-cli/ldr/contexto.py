"""ldr contexto: o que um agente precisa saber antes de mexer no Donnie, numa página (Markdown).

Junta as regras de trabalho, as versões publicadas, os PRs abertos, os números do painel (com a chave de leitura), os
experimentos em teste e o plano em docs/plano-*.md. Feito para ser a primeira leitura de um agente (ou a ferramenta
`contexto` do ldr mcp).
"""

from pathlib import Path

from ldr import experimentos, instalar, net, painel
from ldr.config import chave_painel
from ldr.util import LdrErro, pct

REGRAS = """\
## Regras (combinadas depois da 0.1.6)
1. **Uma mudança de comportamento por versão**, cada uma atrás da sua chave `DONNIE_*`; espere cerca de um dia de
   dados no painel antes da próxima. `ldr release checar` confere.
2. **Nunca mude a medição junto** (o que vai para o log da partida, como a queda é registrada). Mudança de medição é
   uma versão própria, anunciada e registrada em `.ldr/medicao.toml`.
3. **Julgue pelas métricas que não dependem da medição**: partidas de 10 min ou mais (long10), FPS por versão e a
   comparação nos mesmos PCs (`ldr avaliar`). O "caiu" só entre versões que medem igual.
4. **Mudança nova entra desligada** (`asked_for!`), vira experimento A/B (`ldr experimento novo`), e só vira padrão
   quando `ldr experimento resultado` aprova.
5. **Nada do jogo no repositório** (`cargo xtask policy`). Não rode `cargo fmt`.
6. **Diga quando algo foi só compilado**: correção de tela ou nativa pede um teste no Windows.
7. **Nunca publique release nem faça merge sem o Rafa pedir na hora.**
8. Crédito de quem fez: `(From dono/repo sha)` no commit e no comentário.
9. **Cada PC é um PC**: um resultado só vale para as famílias de placa que testaram (`ldr experimento resultado`
   mostra por família e quem falta). Ajuste de uma máquina vai no perfil dela (`ldr perfil`), não no padrão.
10. **Mudança local não se perde**: `ldr patch salvar` antes de atualizar; `ldr patch aplicar` reaplica na versão nova.
"""


def montar(cfg, repo=None, dias=14):
    partes = ["# Contexto do Donnie (gerado pelo ldr contexto)", "", REGRAS]
    repo_gh = cfg.get("donnie_repo", "RParagon/Donnie")
    try:
        nv = instalar.disponiveis(repo_gh, "nvidia")
        amd = instalar.disponiveis(repo_gh, "amd")
        est = lambda l, c: next((r["versao"] for r in l if r["canal"] == c), "-")  # noqa: E731
        partes += ["## Versões publicadas",
                   f"- NVIDIA: estável {est(nv, 'estavel')}, teste {est(nv, 'teste')}",
                   f"- AMD: estável {est(amd, 'estavel')}, teste {est(amd, 'teste')}", ""]
    except LdrErro as e:
        partes += ["## Versões publicadas", f"- (não deu para ler: {e})", ""]
    try:
        prs = net.gh(f"repos/{repo_gh}/pulls", state="open", per_page=20)
        partes += ["## PRs abertos"] + [f"- #{p['number']} `{p['head']['ref']}`: {p['title']}" for p in prs] + (["- nenhum"] if not prs else []) + [""]
    except LdrErro as e:
        partes += ["## PRs abertos", f"- (não deu para ler: {e})", ""]
    if chave_painel():
        for port in ("donnie", "donnieamd"):
            try:
                vs = painel.versoes(cfg, port, dias)["versoes"][:5]
                partes += [f"## Painel: {port}, últimos {dias} dias", "| versão | PCs | partidas | caiu | 10 min+ | FPS | FPS c/ FG |", "|---|---|---|---|---|---|---|"]
                partes += [f"| {v['versao']} | {v['pcs']} | {v['partidas']} | {pct(v['caiu'])} | {pct(v['long10'])} | {v['fps']} | {v['fps_fg']} |" for v in vs]
                partes.append("")
            except LdrErro as e:
                partes += [f"## Painel: {port}", f"- (não deu para ler: {e})", ""]
    else:
        partes += ["## Painel", "- sem LDR_PAINEL_CHAVE: os números do painel ficam de fora", ""]
    try:
        lista = experimentos.carregar(cfg, repo)
        partes += ["## Experimentos"] + [f"- `{e['id']}` ({e.get('estado')}): {e.get('titulo', '')}" for e in lista] + (["- nenhum ainda"] if not lista else []) + [""]
    except LdrErro as e:
        partes += ["## Experimentos", f"- (não deu para ler: {e})", ""]
    if repo:
        planos = sorted(Path(repo).glob("docs/plano-*.md"))
        if planos:
            partes += ["## Planos"] + [f"- `{p.relative_to(repo)}`: " + (p.read_text(encoding='utf-8').splitlines() or [''])[0].lstrip('# ') for p in planos] + [""]
    partes += ["## Comandos úteis",
               "- `ldr painel versoes` · `ldr avaliar <versão>` · `ldr painel erros`",
               "- `ldr chaves diff <tag> HEAD` · `ldr release checar --versao X`",
               "- `ldr experimento listar|novo|resultado` · `ldr forks novidades --desde 7d` · `ldr backup verificar`", ""]
    return {"markdown": "\n".join(partes)}

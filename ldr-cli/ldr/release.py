"""ldr release checar: as travas antes de publicar uma versão do Donnie (a regra combinada depois da 0.1.6).

  1. uma mudança de comportamento por versão (chave nova ligada, padrão de chave trocado, opção do `donnie play`);
     desligar várias chaves de uma vez para voltar ao que funcionava conta como uma reversão só;
  2. nunca mudança de medição (o que o launcher lê para contar quedas e FPS) junto de mudança de comportamento;
  3. NOVIDADES.md com a versão; chaves novas documentadas;
  4. NVIDIA e AMD no mesmo dia: aviso (a 0.1.6 saiu assim);
  5. a versão anterior com pelo menos um dia de dados no painel.

Nunca publica nada: diz se pode e o que falta. Quem decide publicar é o Rafa.
"""

import calendar
import re
import shutil
import subprocess
import time

from ldr import ui
from ldr import donnie_src, net, regras
from ldr.util import LdrErro, cor, titulo, veredito_cor


def _item(lista, id_, nivel, texto, **extra):
    lista.append({"id": id_, "nivel": nivel, "texto": texto, **extra})


def _linhas_mudadas(diff):
    """{arquivo: [linhas de código mudadas]}, sem comentários e sem os textos do menu (L3(...))."""
    out, atual = {}, None
    for l in diff.splitlines():
        if l.startswith("+++ "):
            atual = l[6:] if l.startswith("+++ b/") else None
            continue
        if atual is None or l.startswith("---") or l[:1] not in "+-":
            continue
        corpo = l[1:].strip()
        if not corpo or corpo.startswith("//") or "L3(" in corpo or corpo.startswith(("about:", "label:")):
            continue
        out.setdefault(atual, []).append(corpo)
    return out


def checar(repo, base=None, topo="HEAD", versao=None, permitir=None, motivo=None, politica=False, online=True,
           repo_github="RParagon/Donnie"):
    base = base or donnie_src.ultima_tag(repo)
    if not base:
        raise LdrErro("nenhuma tag donnie-v* para comparar", dica="passe --base <ref> (busque as tags: git fetch --tags)")
    dc = donnie_src.diff_chaves(repo, base, topo)
    mud = donnie_src.arquivos_mudados(repo, base, topo)
    nomes = [m["arquivo"] for m in mud]
    itens = []

    # 1. mudanças de comportamento
    comportamento = []
    for n, c in sorted(dc["novas"].items()):
        if c["padrao"] == "ligada" and c.get("play") is None:
            comportamento.append({"tipo": "chave nova ligada", "chave": n})
        elif c.get("play") not in (None, "0", ""):
            comportamento.append({"tipo": "chave nova ligada pelo play", "chave": n, "valor": c["play"]})
    desligadas = []
    for n, (de, para) in sorted(dc["padrao_mudou"].items()):
        if para == "desligada":
            desligadas.append(n)
        else:
            comportamento.append({"tipo": "padrão trocado para ligada", "chave": n})
    for n, (de, para) in sorted(dc["play_mudou"].items()):
        if n in dc["novas"]:
            continue
        if para in (None, "0", "") and de not in (None, "0", ""):
            desligadas.append(n)
        else:
            comportamento.append({"tipo": "opção do donnie play", "chave": n, "de": de, "para": para})
    if desligadas:
        comportamento.append({"tipo": "reversão (chaves desligadas)", "chaves": sorted(set(desligadas))})
    linhas_por_arquivo = _linhas_mudadas(donnie_src.diff_texto(repo, base, topo, ["crates", "apps", "amd"]))
    for arq, padroes in regras.comportamento(repo).items():
        achou = [l for l in linhas_por_arquivo.get(arq, []) if any(re.search(p, l) for p in padroes)]
        if achou:
            comportamento.append({"tipo": "modos ou recomendação do F1", "chave": arq, "linhas": len(achou)})
    n_comp = len(comportamento)
    limite = permitir if permitir is not None else 1
    if n_comp <= 1:
        _item(itens, "comportamento", "ok", f"{n_comp} mudança de comportamento", mudancas=comportamento)
    elif permitir is not None and n_comp <= limite and motivo:
        _item(itens, "comportamento", "aviso", f"{n_comp} mudanças de comportamento, permitidas: {motivo}", mudancas=comportamento)
    else:
        _item(itens, "comportamento", "erro",
              f"{n_comp} mudanças de comportamento numa versão só (a regra é uma por versão, cada uma com a sua chave)",
              mudancas=comportamento)
    incertas = sorted(n for n, c in dc["novas"].items() if c["padrao"] not in ("ligada", "desligada") and c.get("play") is None)
    if incertas:
        _item(itens, "padrao_incerto", "aviso",
              f"{len(incertas)} chaves novas sem padrão claro no código: confirme que ficam desligadas (use asked_for!)",
              chaves=incertas)
    codigo = [n for n in nomes if n.endswith(".rs") and n.startswith(("crates/", "apps/"))]
    com_codigo = sorted({a for a in codigo if linhas_por_arquivo.get(a)})
    if com_codigo:
        # o checar só enxerga chaves e tabelas: uma mudança dentro de uma chave antiga (a DONNIE_CLOSE_RECOVER na 0.2.1)
        # passa por ele; alguém confirma
        _item(itens, "codigo", "aviso",
              f"{len(com_codigo)} arquivos de código mudaram: o checar só vê chaves e tabelas; confirme que cada mudança "
              "está atrás de uma chave ou é uma correção sem efeito para quem joga", arquivos=com_codigo[:30])

    # 2. medição
    med = regras.medicao(repo)
    tocados = [n for n in nomes if n in med["arquivos"]]
    linhas = [l for ls in linhas_por_arquivo.values() for l in ls]
    trechos = sorted({p for p in med["padroes"] for l in linhas if p in l})
    mexeu_medicao = bool(tocados or trechos)
    if mexeu_medicao and n_comp:
        _item(itens, "medicao", "erro", "mudança de medição junto de mudança de comportamento: separe em duas versões",
              arquivos=tocados, trechos=trechos)
    elif mexeu_medicao:
        _item(itens, "medicao", "aviso", "esta versão muda a medição: anuncie, e registre em .ldr/medicao.toml para o \"caiu\" não ser comparado através dela",
              arquivos=tocados, trechos=trechos)
    else:
        _item(itens, "medicao", "ok", "medição igual à da versão anterior")

    # 3. NOVIDADES e documentação das chaves novas
    try:
        novidades = donnie_src.git(repo, "show", f"{topo}:NOVIDADES.md")
    except LdrErro:
        novidades = ""
    if versao:
        if re.search(rf"^##\s+{re.escape(versao)}\b", novidades, re.M):
            _item(itens, "novidades", "ok", f"NOVIDADES.md tem a {versao}")
        else:
            _item(itens, "novidades", "erro", f"NOVIDADES.md não tem a seção \"## {versao}\"")
    elif "NOVIDADES.md" not in nomes:
        _item(itens, "novidades", "aviso", "NOVIDADES.md não mudou desde a versão anterior")
    else:
        _item(itens, "novidades", "ok", "NOVIDADES.md atualizado")
    if dc["novas"]:
        try:
            docs = novidades + donnie_src.git(repo, "grep", "-h", "-I", "-o", "-E", r"DONNIE_[A-Z0-9_]+", topo, "--", "docs", ok=(0, 1))
        except LdrErro:
            docs = novidades
        sem_doc = sorted(n for n in dc["novas"] if n not in docs)
        if sem_doc:
            _item(itens, "chaves_doc", "aviso", f"{len(sem_doc)} chaves novas sem menção em NOVIDADES.md ou docs/", chaves=sem_doc)
        else:
            _item(itens, "chaves_doc", "ok", "chaves novas documentadas")

    # 4. NVIDIA e AMD juntos
    nv = any(n.startswith(("crates/", "apps/")) for n in nomes)
    amd = any(n.startswith("amd/") for n in nomes)
    if nv and amd:
        _item(itens, "dois_pacotes", "aviso", "muda o NVIDIA e o AMD juntos: publique um, espere os números, depois o outro")

    # 5. a anterior já tem dados?
    if online:
        try:
            rel = net.gh(f"repos/{repo_github}/releases/tags/{base}")
            pub = calendar.timegm(time.strptime(rel["published_at"], "%Y-%m-%dT%H:%M:%SZ"))
            horas = (time.time() - pub) / 3600
            if horas < 24:
                _item(itens, "dados", "aviso", f"a {base} saiu há {horas:.0f} h: espere cerca de um dia de dados no painel antes da próxima")
            else:
                _item(itens, "dados", "ok", f"a {base} saiu há {horas / 24:.1f} dias")
        except LdrErro as e:
            _item(itens, "dados", "pulado", f"não deu para ver a data da {base}: {e}")

    # 6. política de arquivos (nada do jogo no repositório)
    if politica:
        if shutil.which("cargo"):
            r = subprocess.run(["cargo", "xtask", "policy"], cwd=repo, capture_output=True, text=True)
            _item(itens, "politica", "ok" if r.returncode == 0 else "erro",
                  "cargo xtask policy passou" if r.returncode == 0 else "cargo xtask policy falhou: " + (r.stdout + r.stderr)[-400:])
        else:
            _item(itens, "politica", "pulado", "sem cargo nesta máquina: o CI roda a política")

    erros = [i for i in itens if i["nivel"] == "erro"]
    return {"base": base, "topo": topo, "versao": versao, "resultado": "falhou" if erros else "passou",
            "comportamento": comportamento, "chaves": {"novas": sorted(dc["novas"]), "padrao_mudou": dc["padrao_mudou"],
                                                        "play_mudou": dc["play_mudou"], "sairam": dc["sairam"]},
            "arquivos": len(nomes), "itens": itens}


SIMBOLO = {"ok": ("✔", "verde"), "aviso": ("!", "amarelo"), "erro": ("✘", "vermelho"), "pulado": ("·", "cinza")}


def texto(d):
    out = [titulo(f"release checar: {d['base']} → {d['topo']}" + (f" (versão {d['versao']})" if d["versao"] else "")),
           ui.fraco(f"  {d['arquivos']} arquivos mudaram")]
    for i in d["itens"]:
        s, c = SIMBOLO[i["nivel"]]
        out.append(f"  {ui.pinta(s, c, negrito=True)} {i['texto']}")
        for m in i.get("mudancas", []):
            alvo = m.get("chave") or ", ".join(m.get("chaves", []))
            extra = f" = {m['valor']}" if "valor" in m else (f": {m['de']} → {m['para']}" if "de" in m else "")
            out.append(f"      - {m['tipo']}: {alvo}{extra}")
        for k in ("chaves", "arquivos", "trechos"):
            if i.get(k) and i["id"] != "comportamento":
                out.append("      " + ", ".join(i[k][:12]) + (" …" if len(i[k]) > 12 else ""))
    out.append(ui.veredito(d["resultado"], rotulo="resultado"))
    return "\n".join(out)

"""ldr windows: deixa o LDR à mão no Windows, sem instalador.

  - copia o ldr.exe para %LOCALAPPDATA%\\Programs\\LDR e põe essa pasta no PATH do usuário: em qualquer terminal novo,
    `ldr` funciona (inclusive no "Abrir no Terminal" do botão direito do Windows 11);
  - põe "Abrir o LDR aqui" no botão direito de pastas: na pasta do jogo, abre o terminal já nela e roda o ldr, que acha o
    jogo pela pasta (sistema.jogo_aqui).

Só no usuário atual (HKCU): não pede administrador e `ldr windows --desfazer` tira tudo. Rodando pelo Python (sem o
ldr.exe), a pasta recebe um ldr.cmd que chama o Python com o código daqui.
"""

import os
import shutil
import sys
from pathlib import Path

from ldr.util import LdrErro

ROTULO = "Abrir o LDR aqui"
CHAVE = "LDR"
MENUS = (r"Software\Classes\Directory\Background\shell", r"Software\Classes\Directory\shell")


def pasta_bin():
    base = os.environ.get("LOCALAPPDATA") or str(Path.home() / "AppData" / "Local")
    return Path(base) / "Programs" / "LDR"


def _frozen():
    return bool(getattr(sys, "frozen", False))


def comando_menu(ldr, wt=None, alvo="%V"):
    """A linha do botão direito. Com o Windows Terminal: wt -d "<pasta>." (o ponto evita que a barra final de C:\\ escape
    a aspa); sem ele, o cmd. Os dois com cmd /k: depois do ldr o terminal fica aberto para mais comandos."""
    if wt:
        return f'"{wt}" -d "{alvo}." cmd.exe /k "{ldr}"'
    return f'cmd.exe /k cd /d "{alvo}" & "{ldr}"'


def tem_no_path(pasta, path):
    alvo = os.path.normcase(os.path.normpath(str(pasta)))
    return any(os.path.normcase(os.path.normpath(os.path.expandvars(p.strip()))) == alvo for p in (path or "").split(";") if p.strip())


def path_com(pasta, path):
    if tem_no_path(pasta, path):
        return path
    return (path.rstrip(";") + ";" if path else "") + str(pasta)


def path_sem(pasta, path):
    alvo = os.path.normcase(os.path.normpath(str(pasta)))
    return ";".join(p for p in (path or "").split(";")
                    if p.strip() and os.path.normcase(os.path.normpath(os.path.expandvars(p.strip()))) != alvo)


def plano(bin_, frozen, exe, wt, path_atual, menu=True):
    """O que o `ldr windows` faz (sem mexer em nada): para mostrar antes e para testar fora do Windows."""
    alvo = bin_ / ("ldr.exe" if frozen else "ldr.cmd")
    acoes = []
    if frozen:
        mesmo = alvo.exists() and Path(exe).resolve() == alvo.resolve()
        if not mesmo:  # já existe: troca pela versão que está rodando (é assim que o ldr de lá se atualiza)
            acoes.append(("copiar", str(exe), str(alvo)))
    else:
        raiz = Path(__file__).resolve().parents[1]
        acoes.append(("escrever", str(alvo), f'@echo off\r\n"{exe}" "{raiz / "ldr_exe.py"}" %*\r\n'))
    novo = path_com(bin_, path_atual)
    if novo != path_atual:
        acoes.append(("path", novo))
    if menu:
        for base, alvo_menu in zip(MENUS, ("%V", "%1")):
            acoes.append(("menu", base, comando_menu(alvo, wt, alvo_menu), str(alvo if frozen else exe)))
    return {"pasta": str(bin_), "ldr": str(alvo), "acoes": acoes, "path_ja_tinha": novo == path_atual}


def _ler_path():
    import winreg

    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as k:
        try:
            return winreg.QueryValueEx(k, "Path")[0]
        except FileNotFoundError:
            return ""


def _gravar_path(valor):
    import winreg

    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment", 0, winreg.KEY_SET_VALUE) as k:
        winreg.SetValueEx(k, "Path", 0, winreg.REG_EXPAND_SZ, valor)
    _avisar_windows()


def _avisar_windows():
    """WM_SETTINGCHANGE: o Explorer relê o PATH, e os terminais que ele abrir depois já veem o ldr."""
    try:
        import ctypes

        r = ctypes.c_ulong()
        ctypes.windll.user32.SendMessageTimeoutW(0xFFFF, 0x001A, 0, "Environment", 0x0002, 5000, ctypes.byref(r))
    except Exception:
        pass


def _gravar_menu(base, comando, icone):
    import winreg

    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, f"{base}\\{CHAVE}") as k:
        winreg.SetValueEx(k, "", 0, winreg.REG_SZ, ROTULO)
        winreg.SetValueEx(k, "Icon", 0, winreg.REG_SZ, icone)
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, f"{base}\\{CHAVE}\\command") as k:
        winreg.SetValueEx(k, "", 0, winreg.REG_SZ, comando)


def _tirar_menu(base):
    import winreg

    for sub in (f"{base}\\{CHAVE}\\command", f"{base}\\{CHAVE}"):
        try:
            winreg.DeleteKey(winreg.HKEY_CURRENT_USER, sub)
        except FileNotFoundError:
            pass


def _wt():
    return shutil.which("wt") or shutil.which("wt.exe")


def integrado():
    """Se o ldr já está no PATH do usuário (para a tela inicial oferecer o `ldr windows`)."""
    if os.name != "nt":
        return True
    try:
        return tem_no_path(pasta_bin(), _ler_path()) and any((pasta_bin() / n).exists() for n in ("ldr.exe", "ldr.cmd"))
    except OSError:
        return False


def integrar(menu=True, simular=False):
    if os.name != "nt" and not simular:
        raise LdrErro("ldr windows é só no Windows", dica="no Linux: ponha o ldr no PATH (ex.: ~/.local/bin)")
    bin_ = pasta_bin()
    p = plano(bin_, _frozen(), sys.executable, _wt(), "" if simular else _ler_path(), menu)
    if simular:
        return {**p, "feito": False}
    bin_.mkdir(parents=True, exist_ok=True)
    for a in p["acoes"]:
        if a[0] == "copiar":
            try:
                shutil.copy2(a[1], a[2])
            except PermissionError:
                raise LdrErro(f"não deu para trocar {a[2]}: tem um ldr aberto de lá",
                              dica="feche os outros terminais com o ldr e rode de novo") from None
        elif a[0] == "escrever":
            Path(a[1]).write_text(a[2], encoding="utf-8")
        elif a[0] == "path":
            _gravar_path(a[1])
        elif a[0] == "menu":
            _gravar_menu(a[1], a[2], a[3] + ",0")
    return {**p, "feito": True}


def desfazer():
    if os.name != "nt":
        raise LdrErro("ldr windows é só no Windows")
    bin_ = pasta_bin()
    atual = _ler_path()
    novo = path_sem(bin_, atual)
    if novo != atual:
        _gravar_path(novo)
    for base in MENUS:
        _tirar_menu(base)
    tirados = []
    for n in ("ldr.cmd", "ldr.exe"):
        f = bin_ / n
        if f.exists() and (not _frozen() or Path(sys.executable).resolve() != f.resolve()):
            f.unlink()
            tirados.append(str(f))
    return {"pasta": str(bin_), "tirou_do_path": novo != atual, "arquivos": tirados, "feito": True, "desfeito": True}


def texto(d):
    from ldr import ui

    if d.get("desfeito"):
        return ui.ok("o LDR saiu do PATH e do botão direito") + ("\n" + ui.fraco("  apagado: " + ", ".join(d["arquivos"]))
                                                               if d["arquivos"] else "")
    feito = d.get("feito")
    linhas = [ui.kv([("ldr", d["ldr"]), ("PATH", "já tinha" if d["path_ja_tinha"] else ("posto" if feito else "vai pôr")),
                     ("botão direito", ROTULO if any(a[0] == "menu" for a in d["acoes"]) else "não")], recuo=0)]
    out = [ui.caixa(linhas, titulo="LDR no Windows" + ("" if feito else " (simulado)"), cor="rosa")]
    if feito:
        out += ["", ui.passos([
            ("feche este terminal", "os terminais abertos antes não veem o PATH novo"),
            ("na pasta do jogo: botão direito > " + ROTULO, "no Windows 11 fica em \"Mostrar mais opções\"; ou botão "
             "direito > Abrir no Terminal e digite ldr"),
            ("o ldr acha o jogo pela pasta", "ldr doutor confere tudo"),
        ])]
    out.append(ui.rodape("ldr windows --desfazer (tira tudo)", "ldr windows --sem-menu (só o PATH)"))
    return "\n".join(out)

"""
Transforma o trainer de exemplo do ScriptHook VI no Menu do Rafa:
  - controle (rafa_pad.hpp): RB + seta esquerda abre, setas andam e mudam, A escolhe, B volta;
  - português do Brasil (rafa_pt.hpp), compilado com /utf-8 para os acentos chegarem certos no menu;
  - só o que serve para quem joga: opções que não existem nesta versão do jogo, bloqueadas ou só de log não aparecem;
  - o que travou ou não funcionou em teste fica bloqueado ou "em teste" (rafa::Adjust).

Uso: python aplicar.py <pasta do scripthook-vi>
Se o trainer mudar e um trecho não for achado, para com erro (melhor falhar no build que sair um menu quebrado).
"""
import pathlib
import shutil
import sys

root = pathlib.Path(sys.argv[1])
here = pathlib.Path(__file__).parent
tdir = root / "samples" / "trainer"
for name in ("rafa_pad.hpp", "rafa_pt.hpp"):
    shutil.copy(here / name, tdir / name)


def patch(path, edits):
    s = path.read_text(encoding="utf-8")
    for old, new in edits:
        if s.count(old) != 1:
            sys.exit(f"{path.name} mudou: não achei (ou achei mais de uma vez) {old[:80]!r}")
        s = s.replace(old, new)
    path.write_text(s, encoding="utf-8")


# ------------------------------------------------------------------ trainer_main.cpp: controle e título
patch(tdir / "trainer_main.cpp", [
    ('#include <shvi/vi_ui.hpp>\n', '#include <shvi/vi_ui.hpp>\n\n#include "rafa_pad.hpp"  // controle (Launcher do Rafa)\n'),
    ("shvi::ui::InputQueue g_input;\n", "shvi::ui::InputQueue g_input;\n#ifdef _WIN32\nrafa::Pad g_pad;\n#endif\n"),
    ("        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n",
     "#ifdef _WIN32\n        g_pad.Poll(g_input, menu->IsOpen(), NowMs());  // controle: RB + seta esquerda abre\n#endif\n"
     "        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n"),
    ('    auto menu = std::make_unique<ui::Menu>("VI TRAINER");', '    auto menu = std::make_unique<ui::Menu>("MENU DO RAFA");'),
    ('                menu = std::make_unique<ui::Menu>("VI TRAINER");', '                menu = std::make_unique<ui::Menu>("MENU DO RAFA");'),
])

# ------------------------------------------------------------------ trainer.hpp: português e só o que funciona
patch(tdir / "trainer.hpp", [
    ("#include <vector>\n\nnamespace trainer {", '#include <vector>\n\n#include "rafa_pt.hpp"  // Menu do Rafa: português e ajustes\n\nnamespace trainer {'),
    # antes de decidir o que está disponível
    ("    void Refresh() {\n        haveCore_ = exists_(\"PLAYER_PED_ID\");",
     "    void Refresh() {\n        rafa::Adjust(features_);  // Menu do Rafa: bloqueia o que travou, põe em teste o que não funcionou\n"
     "        haveCore_ = exists_(\"PLAYER_PED_ID\");"),
    # etiquetas e dicas em português
    ('        if (f.blocked && !settings.runBlocked) return "BLOCKED";\n        if (!f.available) return "N/A";\n'
     '        if (f.experimental) return settings.allowExperimental ? "EXP" : "LOCKED";',
     '        if (f.blocked && !settings.runBlocked) return rafa::Pt("BLOCKED");\n        if (!f.available) return rafa::Pt("N/A");\n'
     '        if (f.experimental) return rafa::Pt(settings.allowExperimental ? "EXP" : "LOCKED");'),
    ('        if (f.blocked && !settings.runBlocked) return std::string("Blocked: ") + f.blocked;\n'
     '        if (!f.available) return f.missing.empty() ? "Not available in this build" : "Needs " + f.missing;\n'
     '        if (f.experimental && !settings.allowExperimental) return "Experimental: allow it in Settings";\n'
     '        if (f.experimental) return std::string("Experimental: ") + (f.guess ? "an argument is assumed" : "native names are unconfirmed");',
     '        if (f.blocked && !settings.runBlocked) return std::string("Bloqueado: ") + f.blocked;\n'
     '        if (!f.available) return rafa::Pt("Not available in this build");\n'
     '        if (f.experimental && !settings.allowExperimental) return rafa::Pt("Experimental: allow it in Settings");\n'
     '        if (f.experimental) return rafa::Pt("Experimental: an argument is assumed");'),
    # páginas e títulos
    ("pages[c] = &menu.AddPage(CategoryName(static_cast<Category>(c)));",
     "pages[c] = &menu.AddPage(rafa::Pt(CategoryName(static_cast<Category>(c))));"),
    ('        Page& set = menu.AddPage("SETTINGS");', '        Page& set = menu.AddPage(rafa::Pt("SETTINGS"));'),
    # contagem e lista: só as opções que aparecem
    ("            for (auto& f : features_)\n                if (static_cast<int>(f.cat) == c) { ++total; usable += Usable(f) ? 1 : 0; }",
     "            for (auto& f : features_)\n                if (static_cast<int>(f.cat) == c && Shown(f)) { ++total; usable += Usable(f) ? 1 : 0; }\n"
     "            if (total == 0) continue;  // categoria sem nada que funcione: não aparece"),
    ("            menu.Root().Submenu(kTitles[c], *pages[c]).Tag(count, kTagCount).Hint(kHints[c]);",
     "            menu.Root().Submenu(rafa::Pt(kTitles[c]), *pages[c]).Tag(count, kTagCount).Hint(rafa::Pt(kHints[c]));"),
    ('        menu.Root().Submenu("Settings", set).Hint("Experimental features, re-apply interval, status line");',
     '        menu.Root().Submenu(rafa::Pt("Settings"), set).Hint(rafa::Pt("Experimental features, re-apply interval, status line"));\n'
     '        const char* pendingHead = nullptr;  // Menu do Rafa: a seção sai antes da primeira opção dela que aparece\n'
     '        Page* pendingPage = nullptr;'),
    ("            Page& p = *pages[c];\n            if (entry.first) p.Section(entry.first);\n            Feature* fp = entry.second;\n            Feature& f = *fp;\n",
     "            Page& p = *pages[c];\n            Feature* fp = entry.second;\n            Feature& f = *fp;\n"
     "            if (!Shown(f)) continue;  // Menu do Rafa: some o que não existe, está bloqueado ou só escreve no log\n"
     "            if (entry.first) { pendingHead = entry.first; pendingPage = &p; }\n"
     "            if (pendingHead && pendingPage == &p) { p.Section(rafa::Pt(pendingHead)); pendingHead = nullptr; }\n"
     "            std::vector<std::string> ptOptions;\n"
     "            for (const auto& o : f.options) ptOptions.push_back(rafa::Pt(o));\n"),
    ("                case Kind::Action: p.Button(f.label, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Toggle: p.Toggle(f.label, &f.on, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Int: p.Int(f.label, &f.i, f.imin, f.imax, f.istep, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Float: p.Float(f.label, &f.f, f.fmin, f.fmax, f.fstep, 2, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Choice: p.Choice(f.label, &f.i, f.options, [this, fp] { Activate(*fp); }); break;",
     "                case Kind::Action: p.Button(rafa::Pt(f.label), [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Toggle: p.Toggle(rafa::Pt(f.label), &f.on, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Int: p.Int(rafa::Pt(f.label), &f.i, f.imin, f.imax, f.istep, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Float: p.Float(rafa::Pt(f.label), &f.f, f.fmin, f.fmax, f.fstep, 2, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Choice: p.Choice(rafa::Pt(f.label), &f.i, ptOptions, [this, fp] { Activate(*fp); }); break;"),
    ('        set.Toggle("Allow experimental features", &settings.allowExperimental)\n'
     '            .Hint("Runs features whose natives or arguments are not confirmed yet")\n'
     '            .Int("Re-apply interval (ms)", &settings.reapplyMs, 100, 5000, 50)\n'
     '            .Hint("How often held toggles are applied again")\n'
     '            .Toggle("Status line", &settings.showStatus)\n'
     '            .Hint("Position, heading and speed at the top left")\n'
     '            .Button("Log feature availability", [this] { LogAvailability(); })\n'
     '            .Hint("Writes every feature\'s state to shvi.log");',
     '        set.Toggle(rafa::Pt("Allow experimental features"), &settings.allowExperimental)\n'
     '            .Hint(rafa::Pt("Runs features whose natives or arguments are not confirmed yet"))\n'
     '            .Int(rafa::Pt("Re-apply interval (ms)"), &settings.reapplyMs, 100, 5000, 50)\n'
     '            .Hint(rafa::Pt("How often held toggles are applied again"))\n'
     '            .Toggle(rafa::Pt("Status line"), &settings.showStatus)\n'
     '            .Hint(rafa::Pt("Position, heading and speed at the top left"))\n'
     '            .Button(rafa::Pt("Log feature availability"), [this] { LogAvailability(); })\n'
     '            .Hint(rafa::Pt("Writes every feature\'s state to shvi.log"));'),
    # o que aparece no menu
    ("    bool Usable(const Feature& f) const {",
     "    // Menu do Rafa: aparece o que existe nesta versão do jogo, não está bloqueado e não é só de log\n"
     "    bool Shown(const Feature& f) const { return f.available && !rafa::Hidden(f.id); }\n"
     "    bool Usable(const Feature& f) const {"),
])

# ------------------------------------------------------------------ ui.hpp: o rodapé do menu
patch(root / "sdk" / "include" / "shvi" / "ui.hpp", [
    ('case Item::Toggle: hint = "Enter  switch on / off"; break;',
     'case Item::Toggle: hint = "Enter / A  liga e desliga      Backspace / B  volta"; break;'),
    ('case Item::Int: case Item::Float: case Item::Choice: hint = "Left / Right  change"; break;',
     'case Item::Int: case Item::Float: case Item::Choice: hint = "Setas esquerda / direita  mudam o valor"; break;'),
    ('case Item::Submenu: hint = "Enter  open      Backspace  back"; break;',
     'case Item::Submenu: hint = "Enter / A  abre      Backspace / B  volta"; break;'),
    ('case Item::Button: hint = "Enter  run"; break;', 'case Item::Button: hint = "Enter / A  executa      Backspace / B  volta"; break;'),
])

# ------------------------------------------------------------------ CMake: acentos (UTF-8) no trainer
patch(root / "CMakeLists.txt", [
    ("shvi_add_mod(trainer SOURCES samples/trainer/trainer_main.cpp NO_INSTALL)\n",
     "shvi_add_mod(trainer SOURCES samples/trainer/trainer_main.cpp NO_INSTALL)\n"
     "if(MSVC)\n  target_compile_options(trainer PRIVATE /utf-8)  # Menu do Rafa: acentos em UTF-8 no menu\nendif()\n"),
])
print("Menu do Rafa aplicado: controle, português e só o que funciona")

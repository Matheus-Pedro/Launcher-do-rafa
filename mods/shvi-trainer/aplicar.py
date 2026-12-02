"""
Transforma o trainer de exemplo do ScriptHook VI no Menu do Rafa:
  - controle (rafa_pad.hpp): RB + seta esquerda abre, setas andam e mudam, A escolhe, B volta, LB/RB pulam 8;
  - atalhos (rafa_hotkeys.hpp): F5 criar veículo, F7 tirar procurado, F8 nunca procurado, F9 invencível, com aviso na tela;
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
for name in ("rafa_pad.hpp", "rafa_pt.hpp", "rafa_hotkeys.hpp"):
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
    ('#include <shvi/vi_ui.hpp>\n', '#include <shvi/vi_ui.hpp>\n\n#include "rafa_pad.hpp"  // controle (Launcher do Rafa)\n'
     '#include "rafa_hotkeys.hpp"  // atalhos F5 a F9\n'),
    ("shvi::ui::InputQueue g_input;\n", "shvi::ui::InputQueue g_input;\n#ifdef _WIN32\nrafa::Pad g_pad;\n#endif\nrafa::Hotkeys g_hot;\n"),
    ("void OnKey(std::uint32_t vk, int isDown, void* user) {\n", "void OnKey(std::uint32_t vk, int isDown, void* user) {\n    g_hot.OnKey(vk, isDown);  // Menu do Rafa: F5 a F9\n"),
    # quando o jogo carrega, avisa como abrir o menu (muita gente ligava o mod menu e nunca abria); se em 4 minutos
    # ninguém abriu, lembra uma vez
    ("        t.Tick();\n",
     "        t.Tick();\n"
     "        {  // Menu do Rafa: aviso de como abrir\n"
     "            static std::uint32_t pedSince = 0;\n"
     "            static int hint = 0;\n"
     "            static bool everOpen = false;\n"
     "            everOpen = everOpen || (built && menu->IsOpen());\n"
     "            if (trainer::Valid(t.Context().ped)) {\n"
     "                if (!pedSince) pedSince = now;\n"
     "                if (hint == 0 && now - pedSince > 5000) {\n"
     "                    hint = 1;\n"
     "                    Toast(\"Menu do Rafa pronto: F4 ou, no controle, RB + seta para a esquerda\", 10000);\n"
     "                    api()->log(\"trainer: hint shown\");\n"
     "                } else if (hint == 1 && !everOpen && now - pedSince > 240000) {\n"
     "                    hint = 2;\n"
     "                    Toast(\"Dica: F4 (ou RB + seta para a esquerda) abre o Menu do Rafa\", 8000);\n"
     "                    api()->log(\"trainer: hint repeated\");\n"
     "                }\n"
     "            }\n"
     "        }\n"),
    ("        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n",
     "#ifdef _WIN32\n        g_pad.Poll(g_input, menu->IsOpen(), NowMs());  // controle: RB + seta esquerda abre\n#endif\n"
     "        for (unsigned m = g_hot.Take(), k = 0; m; m >>= 1, ++k)  // atalhos F5 a F9\n"
     "            if (m & 1u) RunHotkey(t, static_cast<int>(k));\n"
     "        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n"),
    # o atalho roda a opção e mostra um aviso por 2,5 s
    ('// "call NAME arg..." in a command file:',
     '// Menu do Rafa: atalhos F5 a F9. Roda a opção como o menu (só se ela estiver disponível) e mostra um aviso.\n'
     'std::string g_toast;\n'
     'std::uint32_t g_toastUntil = 0;\n'
     'void Toast(std::string s, std::uint32_t ms = 2500) { g_toast = std::move(s); g_toastUntil = NowMs() + ms; }\n'
     'void RunHotkey(trainer::Trainer& t, int k) {\n'
     '    struct Hot { const char* id; const char* name; };\n'
     '    static const Hot kHot[] = {{"spawn.vehicle", "Criar veículo"}, {nullptr, nullptr}, {"player.clearwanted", "Procurado tirado"},\n'
     '                               {"player.neverwanted", "Nunca procurado"}, {"player.god", "Invencível"}};\n'
     '    if (k < 0 || k >= static_cast<int>(sizeof(kHot) / sizeof(kHot[0])) || !kHot[k].id) return;\n'
     '    trainer::Feature* f = t.Find(kHot[k].id);\n'
     '    if (!f || !t.Usable(*f)) { Toast(std::string(kHot[k].name) + ": não disponível"); return; }\n'
     '    const bool toggle = f->kind == trainer::Kind::Toggle;\n'
     '    RunStep(t, kHot[k].id, toggle ? (f->on ? "off" : "on") : "", "atalho");\n'
     '    Toast(toggle ? std::string(kHot[k].name) + (f->on ? ": ligado" : ": desligado") : std::string(kHot[k].name));\n'
     '}\n\n'
     '// "call NAME arg..." in a command file:'),
    ("        ui::Submit(backend, menu->Layout(style));\n        wait(0);",
     "        if (!g_toast.empty() && NowMs() < g_toastUntil) {  // Menu do Rafa: aviso do atalho, no alto, no meio\n"
     "            ui::DrawCmd bg, d;\n"
     "            d.kind = ui::DrawCmd::Text;\n"
     "            d.text = g_toast;\n"
     "            d.scale = 0.32f;\n"
     "            d.font = ui::font::Bold;\n"
     "            d.color = {255, 255, 255, 255};\n"
     "            const float padX = 0.012f, h = 0.036f;\n"
     "            bg.kind = ui::DrawCmd::Rect;\n"
     "            bg.w = ui::TextWidth(d.text, d.scale, d.font, style) + 2 * padX;\n"
     "            bg.h = h;\n"
     "            bg.x = 0.5f - bg.w * 0.5f;\n"
     "            bg.y = 0.06f;\n"
     "            bg.color = {12, 5, 23, 225};\n"
     "            d.x = bg.x + padX;\n"
     "            d.y = bg.y + (h - d.scale * style.textHeight) * 0.5f;\n"
     "            ui::DrawCmd edge = bg;\n"
     "            edge.h = 0.003f;\n"
     "            edge.y = bg.y + h - edge.h;\n"
     "            edge.color = style.accent;\n"
     "            backend.Draw(bg);\n"
     "            backend.Draw(edge);\n"
     "            backend.Draw(d);\n"
     "        }\n"
     "        ui::Submit(backend, menu->Layout(style));\n        wait(0);"),
    # todas as teclas no log (eram só as 60 primeiras): o launcher usa para saber qual opção deu erro
    ("            if (keyLog < 60) {", "            if (keyLog < 100000) {"),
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
     "            for (const auto& o : f.options) ptOptions.push_back(f.id == \"spawn.model\" ? rafa::ModelName(o) : rafa::Pt(o));\n"),
    ("                case Kind::Action: p.Button(f.label, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Toggle: p.Toggle(f.label, &f.on, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Int: p.Int(f.label, &f.i, f.imin, f.imax, f.istep, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Float: p.Float(f.label, &f.f, f.fmin, f.fmax, f.fstep, 2, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Choice: p.Choice(f.label, &f.i, f.options, [this, fp] { Activate(*fp); }); break;",
     "                case Kind::Action: p.Button(rafa::Pt(f.label), [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Toggle: p.Toggle(rafa::Pt(f.label), &f.on, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Int: p.Int(rafa::Pt(f.label), &f.i, f.imin, f.imax, f.istep, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Float: p.Float(rafa::Pt(f.label), &f.f, f.fmin, f.fmax, f.fstep, 2, [this, fp] { Activate(*fp); }); break;\n"
     "                case Kind::Choice: p.Choice(rafa::Pt(f.label), &f.i, ptOptions, [this, fp] {\n"
     "                    if (fp->id == \"spawn.category\") JumpToCategory(*fp);  // mesmo sem personagem na tela\n"
     "                    Activate(*fp);\n"
     "                }); break;"),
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

# ------------------------------------------------------------------ trainer.hpp: categorias de veículo e criar veículo de novo
patch(tdir / "trainer.hpp", [
    # Categoria antes do Modelo, na seção Modelos
    ('{C::Spawn, "Models", {"spawn.model",', '{C::Spawn, "Models", {"spawn.category", "spawn.model",'),
    ('        Feature& model = ChoiceList(C::Spawn, "spawn.model",',
     '        // Menu do Rafa: escolher a categoria pula o Modelo para o primeiro veículo dela (lista "Categoria · Nome  0xCHAVE")\n'
     '        ChoiceList(C::Spawn, "spawn.category", "Category", {}, {"(list is empty)"}, [this](Ctx&, Feature& f) { JumpToCategory(f); });\n'
     '        Feature& model = ChoiceList(C::Spawn, "spawn.model",'),
    ('        if (m->options.empty()) m->options.emplace_back("(list is empty)");\n        m->i = 0;\n    }\n',
     '        if (m->options.empty()) m->options.emplace_back("(list is empty)");\n        m->i = 0;\n'
     '        // Menu do Rafa: as categorias, na ordem em que aparecem na lista\n'
     '        if (Feature* c = Find("spawn.category")) {\n'
     '            c->options.clear();\n'
     '            for (const auto& e : m->options) {\n'
     '                std::size_t at = e.find(" \u00b7 ");\n'
     '                if (at == std::string::npos) continue;\n'
     '                std::string cat = e.substr(0, at);\n'
     '                if (std::find(c->options.begin(), c->options.end(), cat) == c->options.end()) c->options.push_back(cat);\n'
     '            }\n'
     '            if (c->options.empty()) c->options.emplace_back("(list is empty)");\n'
     '            c->i = 0;\n'
     '        }\n'
     '    }\n'
     '    void JumpToCategory(Feature& f) {\n'
     '        Feature* m = Find("spawn.model");\n'
     '        if (!m || f.i < 0 || f.i >= static_cast<int>(f.options.size())) return;\n'
     '        const std::string prefix = f.options[static_cast<std::size_t>(f.i)] + " \u00b7 ";\n'
     '        for (std::size_t k = 0; k < m->options.size(); ++k)\n'
     '            if (m->options[k].rfind(prefix, 0) == 0) { m->i = static_cast<int>(k); return; }\n'
     '    }\n'),
    # criar veículo: sem script dono neste quadro, tenta de novo nos próximos (como pessoas e objetos já fazem)
    ("    struct Retry {\n        bool active = false, ped = true;\n        ModelKey model = 0;\n        int attempts = 0;\n        std::uint32_t next = 0;\n    };",
     "    struct Retry {\n        bool active = false, ped = true;\n        ModelKey model = 0;\n        int attempts = 0;\n        std::uint32_t next = 0;\n"
     "        bool vehicle = false;  // Menu do Rafa\n    };"),
    ("        if (retry_.ped) SpawnPed(ctx_, retry_.model);\n        else SpawnObject(ctx_, retry_.model);",
     "        if (retry_.vehicle) SpawnVehicle(ctx_, retry_.model);  // Menu do Rafa\n"
     "        else if (retry_.ped) SpawnPed(ctx_, retry_.model);\n        else SpawnObject(ctx_, retry_.model);"),
    ("        retry_.active = false;\n        StartSpawnWatch(SHVI_ENTITY_VEHICLE, model, p);",
     "        if (!retry_.vehicle || retry_.model != model) retry_.active = false;  // Menu do Rafa: mantém as tentativas\n"
     "        StartSpawnWatch(SHVI_ENTITY_VEHICLE, model, p);"),
    ('        if (!watch_.pin) {\n            Log("trainer: vehicle task could not be pinned; no further attempt will be made");\n            EndWatch();\n        }',
     # Menu do Rafa: o pedido foi aceito (tem tarefa), só não deu para segurar a tarefa. NÃO pede de novo: o
     # primeiro pedido já está na fila do jogo, e cada pedido repetido criava outro veículo, que aparecia depois,
     # fora de ordem ("cliquei na moto e veio o barco"). Confere pela contagem do modelo perto do ponto.
     '        if (!watch_.pin) {  // Menu do Rafa: já está na fila do jogo; pedir de novo criava outro veículo depois\n'
     '            Log("trainer: vehicle task not pinned; watching for the model instead of asking again");\n'
     '            watch_.task = 0;\n'
     '            if (retry_.vehicle) retry_.active = false;\n'
     '            return;\n'
     '        }\n'
     '        if (retry_.vehicle) retry_.active = false;'),
    # o jogo recusou o pedido (sem tarefa: sem script dono neste quadro): aí sim, pede de novo nos próximos quadros
    ("        if (!watch_.task) { EndWatch(); return; }\n        PinWatchedTask();",
     "        if (!watch_.task) { EndWatch(); ScheduleVehicleRetry(model); return; }  // Menu do Rafa: recusado: tenta de novo\n"
     "        PinWatchedTask();"),
    ("    void SpawnObject(const Ctx& c, ModelKey model) {",
     "    void ScheduleVehicleRetry(ModelKey model) {  // Menu do Rafa\n"
     "        if (!retry_.active || !retry_.vehicle || retry_.model != model) { retry_ = Retry{true, false, model, 0, 0}; retry_.vehicle = true; }\n"
     "        if (++retry_.attempts > 30) {\n"
     "            Log(\"trainer: vehicle creation still refused after 30 tries\");\n"
     "            retry_.active = false;\n"
     "            return;\n"
     "        }\n"
     "        retry_.next = ctx_.nowMs + 150;\n"
     "        if (retry_.attempts == 1 || retry_.attempts % 10 == 0) {\n"
     "            char m[96];\n"
     "            std::snprintf(m, sizeof(m), \"trainer: vehicle task not pinned (try %d); trying again on a later tick\", retry_.attempts);\n"
     "            Log(m);\n"
     "        }\n"
     "    }\n"
     "    void SpawnObject(const Ctx& c, ModelKey model) {"),
])

# ------------------------------------------------------------------ visual do launcher, avisos e Diagnóstico
patch(tdir / "trainer.hpp", [
    ("    Settings settings;\n",
     "    Settings settings;\n"
     "    std::function<void(const std::string&)> onNotify;  // Menu do Rafa: aviso na tela\n"
     "    std::function<void()> onDiagnostic;                // Menu do Rafa: botão Diagnóstico\n"),
    ("            if (f.kind == Kind::Toggle) f.on = false;\n            return false;\n        }\n"
     "        if (!Valid(ctx_.ped)) return false;\n        f.lastApply = ctx_.nowMs;\n        if (f.run) f.run(ctx_, f);\n        return true;",
     "            if (f.kind == Kind::Toggle) f.on = false;\n"
     "            if (onNotify) onNotify(f.blocked ? \"Bloqueado: \" + std::string(f.blocked)\n"
     "                                   : f.available ? std::string(\"Em teste: ligue em Configura\u00e7\u00f5es > Op\u00e7\u00f5es em teste\")\n"
     "                                                 : std::string(\"N\u00e3o existe nesta vers\u00e3o do jogo\"));\n"
     "            return false;\n        }\n"
     "        if (!Valid(ctx_.ped)) return false;\n        f.lastApply = ctx_.nowMs;\n        if (f.run) f.run(ctx_, f);\n"
     "        if (onNotify && f.kind == Kind::Action) onNotify(rafa::Pt(f.label));  // o que acabou de ser feito\n"
     "        return true;"),
    ("            .Button(rafa::Pt(\"Log feature availability\"), [this] { LogAvailability(); })\n",
     "            .Button(\"Diagn\u00f3stico (testa as op\u00e7\u00f5es e anota no log)\", [this] { if (onDiagnostic) onDiagnostic(); })\n"
     "            .Hint(\"Roda as op\u00e7\u00f5es seguras uma a uma, por uns 40 s. Depois mande o shvi\\\\shvi.log\")\n"
     "            .Button(rafa::Pt(\"Log feature availability\"), [this] { LogAvailability(); })\n"),
])
patch(tdir / "trainer_main.cpp", [
    # cores do Launcher do Rafa
    ("    ui::Style style;\n",
     "    ui::Style style;\n"
     "    style.rootCaption = \"MENU PRINCIPAL\";\n"
     "    style.accent = {255, 42, 109, 255};\n"
     "    style.highlight = {255, 61, 139, 235};\n"
     "    style.header = {12, 5, 23, 245};\n"
     "    style.sub = {8, 3, 18, 235};\n"
     "    style.background = {11, 5, 23, 215};\n"
     "    style.section = {8, 3, 18, 225};\n"
     "    style.footer = {8, 3, 18, 240};\n"
     "    style.sectionText = {255, 122, 162, 255};\n"
     "    style.switchOn = {61, 220, 151, 255};\n"
     "    t.onNotify = [](const std::string& s) { Toast(s); };\n"
     "    t.onDiagnostic = [] { g_diagStep = 0; g_diagNext = 0; };\n"),
    ("std::string g_toast;\n",
     "// Diagnóstico: as opções seguras, uma a cada 1,5 s; o shvi.log fica com \"diag\" antes de cada uma (uma falha do jogo\n"
     "// aparece logo depois, como \"invoker: native ... faulted\").\n"
     "struct DiagStep { const char* id; const char* arg; };\n"
     "const DiagStep kDiag[] = {\n"
     "    {\"player.heal\", \"\"}, {\"player.god\", \"on\"}, {\"player.god\", \"off\"}, {\"player.clearwanted\", \"\"},\n"
     "    {\"player.neverwanted\", \"on\"}, {\"player.neverwanted\", \"off\"}, {\"player.noragdoll\", \"on\"}, {\"player.noragdoll\", \"off\"},\n"
     "    {\"player.invisible\", \"on\"}, {\"player.invisible\", \"off\"}, {\"player.clean\", \"\"}, {\"weapon.infclip\", \"on\"},\n"
     "    {\"weapon.infclip\", \"off\"}, {\"weapon.fillclip\", \"\"}, {\"veh.repair\", \"\"}, {\"veh.clean\", \"\"}, {\"veh.flip\", \"\"},\n"
     "    {\"time.plus1\", \"\"}, {\"time.minus1\", \"\"}, {\"weather.random\", \"\"}, {\"weather.clear\", \"\"}, {\"world.nocops\", \"on\"},\n"
     "    {\"world.nocops\", \"off\"}, {\"tp.up\", \"\"}, {\"tp.down\", \"\"}, {\"misc.clearfx\", \"\"}, {\"spawn.vehicle\", \"\"},\n"
     "};\n"
     "int g_diagStep = -1;\n"
     "std::uint32_t g_diagNext = 0;\n"
     "std::string g_toast;\n"),
    ("        for (unsigned m = g_hot.Take(), k = 0; m; m >>= 1, ++k)  // atalhos F5 a F9\n",
     "        if (g_diagStep >= 0 && now >= g_diagNext && trainer::Valid(t.Context().ped)) {  // Diagnóstico\n"
     "            const int total = static_cast<int>(sizeof(kDiag) / sizeof(kDiag[0]));\n"
     "            if (g_diagStep == 0) api()->log(\"diag: BEGIN\");\n"
     "            if (g_diagStep >= total) {\n"
     "                api()->log(\"diag: END\");\n"
     "                g_diagStep = -1;\n"
     "                Toast(\"Diagn\u00f3stico pronto: mande o shvi\\\\shvi.log\");\n"
     "            } else {\n"
     "                const DiagStep& st = kDiag[g_diagStep];\n"
     "                char b[96];\n"
     "                std::snprintf(b, sizeof(b), \"diag %d/%d\", g_diagStep + 1, total);\n"
     "                RunStep(t, st.id, st.arg, b);\n"
     "                Toast(std::string(\"Diagn\u00f3stico \") + std::to_string(g_diagStep + 1) + \"/\" + std::to_string(total));\n"
     "                ++g_diagStep;\n"
     "                g_diagNext = now + 1500;\n"
     "            }\n"
     "        }\n"
     "        for (unsigned m = g_hot.Take(), k = 0; m; m >>= 1, ++k)  // atalhos F5 a F9\n"),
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
# ------------------------------------------------------------------ overlay: o menu aparecer nos ports (late attach)
# O mod menu entra quando o jogo já está carregando: a swap chain já existe e os ganchos de criação não a viram. O
# ScriptHook VI então procura a fila de comandos pela última que rodou NA MESMA THREAD do Present (thread_local) e
# desiste depois de 120 quadros. Os ports (Victory e família) desenham numa thread e apresentam em outra: o overlay
# nunca se prendia, e o menu abria sem aparecer (os atalhos F5 a F9 funcionavam). Agora: a mesma tentativa por thread
# primeiro; senão, a fila DIRECT mais recente do mesmo device, de qualquer thread; e não desiste (só avisa no log).
# Teste: shvi_overlay_warp latethread (swap chain antes do Install, ExecuteCommandLists numa thread e Present em outra).
patch(root / "src" / "core" / "overlay_d3d12.cpp", [
    ("    std::mutex mapMu;  // swap chain -> queue, from the creation hooks (AddRef'd queues)\n",
     "    std::mutex mapMu;  // swap chain -> queue, from the creation hooks (AddRef'd queues)\n"
     "    // Menu do Rafa: as filas DIRECT que executaram, de qualquer thread (a mais recente primeiro, AddRef'd, até 8)\n"
     "    std::mutex directMu;\n"
     "    std::vector<ID3D12CommandQueue*> directQueues;\n"
     "    bool loggedGlobalAttach = false;\n"),
    ("void STDMETHODCALLTYPE HookExecute(ID3D12CommandQueue* q, UINT n, ID3D12CommandList* const* lists) {\n"
     "    if (q && q->GetDesc().Type == D3D12_COMMAND_LIST_TYPE_DIRECT) t_lastDirect = q;\n",
     "void RememberDirect(ID3D12CommandQueue* q) {  // Menu do Rafa: a fila para o late attach, de qualquer thread\n"
     "    std::lock_guard<std::mutex> lock(G->directMu);\n"
     "    auto& v = G->directQueues;\n"
     "    if (!v.empty() && v.front() == q) return;  // o caso comum, a cada quadro: nada a fazer\n"
     "    auto it = std::find(v.begin(), v.end(), q);\n"
     "    if (it != v.end()) v.erase(it);\n"
     "    else q->AddRef();\n"
     "    v.insert(v.begin(), q);\n"
     "    if (v.size() > 8) { v.back()->Release(); v.pop_back(); }\n"
     "}\n\n"
     "void STDMETHODCALLTYPE HookExecute(ID3D12CommandQueue* q, UINT n, ID3D12CommandList* const* lists) {\n"
     "    if (q && q->GetDesc().Type == D3D12_COMMAND_LIST_TYPE_DIRECT) { t_lastDirect = q; RememberDirect(q); }\n"),
    # a busca global (antes do SelectChain) e a troca de tela sem o gancho de criação
    ("// True when sc is the swap chain the overlay draws on (attaching it if it is the first).\n",
     "// Menu do Rafa: a fila DIRECT mais recente do device desta swap chain, de qualquer thread (AddRef'd). nullptr = nenhuma.\n"
     "ID3D12CommandQueue* GlobalDirectFor(IDXGISwapChain* sc) {\n"
     "    ID3D12Device* scDevice = nullptr;\n"
     "    if (FAILED(sc->GetDevice(IID_PPV_ARGS(&scDevice)))) return nullptr;\n"
     "    ID3D12CommandQueue* found = nullptr;\n"
     "    {\n"
     "        std::lock_guard<std::mutex> lock(G->directMu);\n"
     "        for (ID3D12CommandQueue* q : G->directQueues) {\n"
     "            ID3D12Device* qDevice = nullptr;\n"
     "            bool same = SUCCEEDED(q->GetDevice(IID_PPV_ARGS(&qDevice))) && qDevice == scDevice;\n"
     "            SafeRelease(qDevice);\n"
     "            if (same) { found = q; found->AddRef(); break; }\n"
     "        }\n"
     "    }\n"
     "    SafeRelease(scDevice);\n"
     "    if (found && !G->loggedGlobalAttach) {\n"
     "        G->loggedGlobalAttach = true;\n"
     "        SHVI_LOG(\"overlay: attach with the game's DIRECT queue from any thread (Menu do Rafa)\");\n"
     "    }\n"
     "    return found;\n"
     "}\n\n"
     "// True when sc is the swap chain the overlay draws on (attaching it if it is the first).\n"),
    # a tela nova do jogo (a de carregamento parou): sem o gancho de criação, a fila DIRECT do device dela
    ("        ID3D12CommandQueue* q = TakeCreationQueue(sc);\n"
     "        if (!q) return false;\n",
     "        ID3D12CommandQueue* q = TakeCreationQueue(sc);\n"
     "        QueueSource takeSource = QueueSource::Creation;\n"
     "        if (!q) { q = GlobalDirectFor(sc); takeSource = QueueSource::ExecuteFallback; }  // Menu do Rafa: criada antes do mod\n"
     "        if (!q) return false;\n"),
    ("        G->othersSinceOurs = 0;\n"
     "        G->loggedOther = false;\n"
     "        return Attach(sc, q, QueueSource::Creation);\n",
     "        G->othersSinceOurs = 0;\n"
     "        G->loggedOther = false;\n"
     "        return Attach(sc, q, takeSource);\n"),
    ("    // Late attach: a swap chain created before Install. Use the last DIRECT queue that\n"
     "    // executed on this thread, if it belongs to the swap chain's device.\n"
     "    if (G->fallbackGaveUp) return false;\n",
     "    // Late attach: a swap chain created before Install. Use the last DIRECT queue that\n"
     "    // executed on this thread, if it belongs to the swap chain's device.\n"),
    ("        if (match) {\n"
     "            lastDirect->AddRef();\n"
     "            return Attach(sc, lastDirect, QueueSource::ExecuteFallback);\n"
     "        }\n"
     "    }\n"
     "    if (++G->unmatchedPresents >= kFallbackPresents) {\n"
     "        G->fallbackGaveUp = true;\n"
     "        SHVI_LOG(\"overlay: no D3D12 queue found for the presenting swap chain after %d presents; \"\n"
     "                 \"only swap chains created from now on can attach\", kFallbackPresents);\n"
     "    }\n"
     "    return false;\n",
     "        if (match) {\n"
     "            lastDirect->AddRef();\n"
     "            return Attach(sc, lastDirect, QueueSource::ExecuteFallback);\n"
     "        }\n"
     "    }\n"
     "    // Menu do Rafa: o jogo apresenta numa thread e desenha em outra. A fila DIRECT mais recente do mesmo device,\n"
     "    // de qualquer thread (os jogos usam uma fila DIRECT para a imagem).\n"
     "    if (ID3D12CommandQueue* found = GlobalDirectFor(sc)) return Attach(sc, found, QueueSource::ExecuteFallback);\n"
     "    if (++G->unmatchedPresents == kFallbackPresents) {  // só avisa: continua tentando (a fila pode aparecer depois)\n"
     "        G->fallbackGaveUp = true;\n"
     "        SHVI_LOG(\"overlay: no D3D12 queue found for the presenting swap chain after %d presents; \"\n"
     "                 \"still trying (Menu do Rafa)\", kFallbackPresents);\n"
     "    }\n"
     "    return false;\n"),
    ("#include <cfloat>\n", "#include <algorithm>\n#include <cfloat>\n"),
])

# o teste do caso dos ports: swap chain antes do Install, ExecuteCommandLists numa thread e Present em outra
patch(root / "tests" / "overlay" / "warp_test.cpp", [
    ("#include <string>\n", "#include <string>\n#include <thread>\n"),
    ("Gpu g;\n", "Gpu g;\nbool g_execOtherThread = false;  // Menu do Rafa: latethread\nIDXGISwapChain3* g_lateSecond = nullptr;  // Menu do Rafa: latetakeover\n"),
    ("    ID3D12CommandList* lists[] = {g.list};\n    g.queue->ExecuteCommandLists(1, lists);\n    bb->Release();\n",
     "    ID3D12CommandList* lists[] = {g.list};\n"
     "    if (g_execOtherThread) std::thread([&] { g.queue->ExecuteCommandLists(1, lists); }).join();  // a thread de desenho do jogo\n"
     "    else g.queue->ExecuteCommandLists(1, lists);\n"
     "    bb->Release();\n"),
    ("    const bool late = mode == \"late\";\n",
     "    const bool late = mode == \"late\" || mode == \"latethread\" || mode == \"latetakeover\";\n"
     "    g_execOtherThread = mode == \"latethread\";\n"),
    # latetakeover: as duas telas existem antes do mod; a primeira (a de carregamento) para e a segunda segue
    ("    if (late) {\n        if (int rc = CreateGpu()) return rc;\n    }\n",
     "    if (late) {\n        if (int rc = CreateGpu()) return rc;\n"
     "        if (mode == \"latetakeover\") { if (int rc = SecondSwapChain(&g_lateSecond)) return rc; }\n    }\n"),
    ("    if (mode == \"recreate\") {",
     "    if (mode == \"latetakeover\") {  // Menu do Rafa: a tela nova foi criada antes do mod (sem o gancho de criação)\n"
     "        IDXGISwapChain3* first = g.swapChain;\n"
     "        g.swapChain = g_lateSecond;\n"
     "        if (int rc = Frames(70)) return rc;\n"
     "        ov::Status st = ov::GetStatus();\n"
     "        CHECK(st.attached && !st.disabled && st.width == 320 && st.height == 200);\n"
     "        Pixel c = ReadPixel(160, 100);\n"
     "        if (!IsColor(c, 255, 0, 0, 255)) PrintPixel(\"centre on the late second swap chain\", c);\n"
     "        CHECK(IsColor(c, 255, 0, 0, 255));\n"
     "        first->Release();\n"
     "        return -1;\n"
     "    }\n"
     "    if (mode == \"recreate\") {"),
    ("\"recreate\"};\n", "\"recreate\", \"latethread\", \"latetakeover\"};\n"),
])
patch(root / "CMakeLists.txt", [
    ("foreach(mode late fp16 fault drawfault closefault disable stale recreate)\n",
     "foreach(mode late fp16 fault drawfault closefault disable stale recreate latethread latetakeover)\n"),
])

print("Menu do Rafa aplicado: controle, português e só o que funciona")

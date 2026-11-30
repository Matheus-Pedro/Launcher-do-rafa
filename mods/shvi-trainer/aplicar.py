"""Põe o controle (rafa_pad.hpp) no trainer de exemplo do ScriptHook VI. Uso: python aplicar.py <pasta do scripthook-vi>"""
import pathlib
import shutil
import sys

root = pathlib.Path(sys.argv[1])
here = pathlib.Path(__file__).parent
trainer = root / "samples" / "trainer" / "trainer_main.cpp"
shutil.copy(here / "rafa_pad.hpp", trainer.parent / "rafa_pad.hpp")
s = trainer.read_text(encoding="utf-8")


def rep(old, new):
    global s
    if s.count(old) != 1:
        sys.exit(f"trainer_main.cpp mudou: não achei {old!r}")
    s = s.replace(old, new)


rep('#include <shvi/vi_ui.hpp>\n', '#include <shvi/vi_ui.hpp>\n\n#include "rafa_pad.hpp"  // controle (Launcher do Rafa)\n')
rep("shvi::ui::InputQueue g_input;\n", "shvi::ui::InputQueue g_input;\n#ifdef _WIN32\nrafa::Pad g_pad;\n#endif\n")
rep("        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n",
    "#ifdef _WIN32\n        g_pad.Poll(g_input, menu->IsOpen(), NowMs());  // controle: RB + seta esquerda abre\n#endif\n"
    "        for (ui::Action a; (a = g_input.Pop()) != ui::Action::None;) {\n")
trainer.write_text(s, encoding="utf-8")
print("controle aplicado no trainer")

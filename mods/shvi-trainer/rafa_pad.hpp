// Controle no mod menu (Launcher do Rafa): o trainer do ScriptHook VI só ouve o teclado; isto lê o controle (XInput,
// o mesmo que o Victory usa) a cada quadro e põe na fila do menu as mesmas teclas do teclado.
//
//   RB + seta para a esquerda   abre / fecha o menu (L3 + R3 é o menu F1 do Victory, por isso outro atalho)
//   setas (cima / baixo)        andar pelas opções (segurar repete)
//   setas (esquerda / direita)  mudar o valor
//   A                           escolher
//   B                           voltar
//   LB / RB                     sobe / desce 8 opções de uma vez (listas compridas)
//
// Só lê o estado do controle (XInputGetState): não tira nada do jogo e não muda o que o jogo recebe.
#pragma once
#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <xinput.h>

#include <cstdint>

#include <shvi/ui.hpp>

namespace rafa {

class Pad {
public:
    void Poll(shvi::ui::InputQueue& q, bool open, std::uint32_t now) {
        if (!tried_) {
            tried_ = true;
            HMODULE m = LoadLibraryW(L"xinput1_4.dll");
            if (!m) m = LoadLibraryW(L"xinput9_1_0.dll");
            if (m) get_ = reinterpret_cast<GetState>(reinterpret_cast<void*>(GetProcAddress(m, "XInputGetState")));
        }
        if (!get_) return;
        // o controle só é lido a cada ~16 ms (o menu não precisa de mais, e não pesa nada com o jogo a 10-30 FPS)
        if (now - lastPoll_ < 16) return;
        lastPoll_ = now;
        WORD b = 0;
        for (DWORD i = 0; i < 4; i++) {
            XINPUT_STATE s{};
            if (get_(i, &s) == ERROR_SUCCESS) { b = s.Gamepad.wButtons; break; }
        }
        const WORD pressed = static_cast<WORD>(b & ~prev_);
        prev_ = b;
        auto key = [&q](std::uint32_t vk) { shvi::ui::InputQueue::OnKey(vk, 1, &q); };

        if ((b & XINPUT_GAMEPAD_RIGHT_SHOULDER) && (pressed & XINPUT_GAMEPAD_DPAD_LEFT)) {
            key(shvi::ui::vk::F4);
            held_ = 0;
            return;
        }
        if (!open) { held_ = 0; return; }
        // LB / RB: pular 8 opções (RB segurado com a seta esquerda é o atalho de fechar, tratado acima)
        if (pressed & XINPUT_GAMEPAD_LEFT_SHOULDER) for (int n = 0; n < 8; n++) key(shvi::ui::vk::Up);
        if (pressed & XINPUT_GAMEPAD_RIGHT_SHOULDER) for (int n = 0; n < 8; n++) key(shvi::ui::vk::Down);
        if (b & XINPUT_GAMEPAD_RIGHT_SHOULDER) { held_ = 0; return; }
        if (pressed & XINPUT_GAMEPAD_A) key(shvi::ui::vk::Return);
        if (pressed & XINPUT_GAMEPAD_B) key(shvi::ui::vk::Back);

        static constexpr WORD kDirs[4] = {XINPUT_GAMEPAD_DPAD_UP, XINPUT_GAMEPAD_DPAD_DOWN, XINPUT_GAMEPAD_DPAD_LEFT,
                                          XINPUT_GAMEPAD_DPAD_RIGHT};
        static constexpr std::uint32_t kKeys[4] = {shvi::ui::vk::Up, shvi::ui::vk::Down, shvi::ui::vk::Left, shvi::ui::vk::Right};
        for (int i = 0; i < 4; i++)
            if (pressed & kDirs[i]) { key(kKeys[i]); held_ = i + 1; heldSince_ = lastRepeat_ = now; }
        if (held_) {
            const int i = held_ - 1;
            if (!(b & kDirs[i])) held_ = 0;
            else if (now - heldSince_ > 400 && now - lastRepeat_ > 110) { key(kKeys[i]); lastRepeat_ = now; }
        }
    }

private:
    using GetState = DWORD(WINAPI*)(DWORD, XINPUT_STATE*);
    GetState get_ = nullptr;
    bool tried_ = false;
    WORD prev_ = 0;
    int held_ = 0;
    std::uint32_t heldSince_ = 0, lastRepeat_ = 0, lastPoll_ = 0;
};

}  // namespace rafa
#endif

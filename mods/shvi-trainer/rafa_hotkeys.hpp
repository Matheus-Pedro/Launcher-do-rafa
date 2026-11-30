// Menu do Rafa: atalhos de teclado, com o menu aberto ou fechado.
//   F5  criar veículo (o modelo escolhido em CRIAR)
//   F7  tirar o procurado
//   F8  nunca procurado (liga / desliga)
//   F9  invencível (liga / desliga)
// A tecla só é anotada aqui (thread da janela); a opção roda no quadro do script, como o resto do menu.
#pragma once
#include <atomic>
#include <cstdint>

namespace rafa {

class Hotkeys {
public:
    static constexpr std::uint32_t kFirst = 0x74;  // VK_F5
    static constexpr int kCount = 5;                // F5..F9

    void OnKey(std::uint32_t vk, int isDown) {
        if (isDown && vk >= kFirst && vk < kFirst + kCount) pending_.fetch_or(1u << (vk - kFirst));
    }
    // As teclas apertadas desde a última vez (bit 0 = F5).
    unsigned Take() { return pending_.exchange(0); }

private:
    std::atomic<unsigned> pending_{0};
};

}  // namespace rafa

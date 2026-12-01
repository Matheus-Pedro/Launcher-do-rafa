// Menu do Rafa: o trainer de exemplo do ScriptHook VI em português do Brasil, só com o que funciona.
//
//   Pt(texto)      a tradução de um texto do menu (sem tradução: o texto como está)
//   Hidden(id)     opções que não aparecem: só escrevem no log, ou não existem nesta versão do jogo
//   Adjust(lista)  antes de o trainer decidir o que está disponível: trava o que travou o jogo em teste e põe como
//                  "em teste" o que não fez nada em jogo (fica atrás de Configurações > Opções em teste)
//
// Aplicado por aplicar.py no trainer.hpp / trainer_main.cpp / ui.hpp (compilado com /utf-8: os acentos chegam certos).
#pragma once
#include <cstring>
#include <string>
#include <unordered_map>
#include <unordered_set>

namespace rafa {

inline const std::unordered_map<std::string, std::string>& PtTable() {
    static const std::unordered_map<std::string, std::string> t = {
        // títulos
        {"VI TRAINER", "MENU DO RAFA"},
        {"PLAYER", "JOGADOR"}, {"WEAPONS", "ARMAS"}, {"VEHICLE", "VEÍCULO"}, {"SPAWN", "CRIAR"}, {"TELEPORT", "TELEPORTE"},
        {"TIME", "HORA"}, {"WEATHER", "CLIMA"}, {"WORLD", "MUNDO"}, {"MISC", "OUTROS"}, {"SETTINGS", "CONFIGURAÇÕES"},
        {"Player", "Jogador"}, {"Weapons", "Armas"}, {"Vehicle", "Veículo"}, {"Spawn", "Criar"}, {"Teleport", "Teleporte"},
        {"Time", "Hora"}, {"Weather", "Clima"}, {"World", "Mundo"}, {"Misc", "Outros"}, {"Settings", "Configurações"},
        // dicas das categorias
        {"Health, wanted level, abilities, movement", "Vida, procurado, habilidades, movimento"},
        {"Ammo, weapon collections, equip", "Munição e armas"},
        {"The vehicle you are in: repair, handling, lights, doors", "O veículo em que você está: consertar, dirigir, luzes, portas"},
        {"Story characters, models, nearby entities", "Veículos, pessoas e objetos"},
        {"Waypoint, slots, coordinates, no-clip", "Marcador do mapa, posições salvas, coordenadas, no-clip"},
        {"Clock, presets, game speed", "Relógio, horários prontos, velocidade do jogo"},
        {"Weather type, rain and wind", "Tipo de clima, chuva e vento"},
        {"Traffic, pedestrians, nearby actions, gravity", "Trânsito, pedestres, ações por perto, gravidade"},
        {"Camera, screen effects, radio, logging", "Câmera, efeitos de tela, rádio"},
        {"Experimental features, re-apply interval, status line", "Opções em teste, linha de posição"},
        // seções
        {"Abilities", "Habilidades"}, {"Ammo", "Munição"}, {"Appearance", "Aparência"}, {"Clean up", "Limpar"},
        {"Condition", "Estado"}, {"Coordinates", "Coordenadas"}, {"Driving", "Direção"}, {"Health", "Vida"},
        {"Lights and doors", "Luzes e portas"}, {"Logging", "Registro"}, {"Models", "Modelos"}, {"Movement", "Movimento"},
        {"Nearby", "Por perto"}, {"Physics", "Física"}, {"Population", "População"}, {"Quick", "Rápido"},
        {"Saved positions", "Posições salvas"}, {"Screen and sound", "Tela e som"}, {"Story", "História"},
        {"Story characters", "Personagens da história"}, {"Wanted level", "Nível de procurado"}, {"More", "Mais"},
        // etiquetas e rodapé
        {"BLOCKED", "BLOQUEADO"}, {"N/A", "N/D"}, {"LOCKED", "EM TESTE"}, {"EXP", "TESTE"},
        {"Not available in this build", "Não existe nesta versão do jogo"},
        {"Experimental: allow it in Settings", "Em teste: ligue em Configurações > Opções em teste"},
        {"Experimental: an argument is assumed", "Em teste: pode não fazer nada ou travar o jogo"},
        {"Experimental: native names are unconfirmed", "Em teste: pode não fazer nada ou travar o jogo"},
        // configurações
        {"Allow experimental features", "Opções em teste"},
        {"Runs features whose natives or arguments are not confirmed yet", "Libera opções ainda não confirmadas: podem não fazer nada ou travar o jogo"},
        {"Re-apply interval (ms)", "Reaplicar a cada (ms)"},
        {"How often held toggles are applied again", "De quanto em quanto tempo as opções ligadas são aplicadas de novo"},
        {"Status line", "Linha de posição"},
        {"Position, heading and speed at the top left", "Posição, direção e velocidade no canto de cima"},
        {"Log feature availability", "Registrar as opções no log"},
        {"Writes every feature's state to shvi.log", "Escreve o estado de cada opção no shvi.log (para mandar quando der problema)"},
        // JOGADOR
        {"Invincible", "Invencível"}, {"Bring the second character here", "Trazer o outro personagem para cá"},
        {"Teleport to the second character", "Ir até o outro personagem"}, {"Heal", "Curar"},
        {"Keep health full", "Vida sempre cheia"}, {"Restore all vitals (health, armour, ...)", "Recuperar tudo (vida, colete...)"},
        {"Keep all vitals full", "Tudo sempre cheio"}, {"Vital index", "Qual atributo"},
        {"Set that vital (fraction of max)", "Valor desse atributo (fração do máximo)"}, {"Max health", "Vida máxima"},
        {"Health recharge multiplier", "Velocidade da recuperação de vida"}, {"Clear wanted level", "Tirar o procurado"},
        {"Never wanted", "Nunca procurado"}, {"Set wanted level", "Definir nível de procurado"},
        {"Max wanted level", "Nível máximo de procurado"}, {"Disable wanted system", "Desligar o sistema de procurado"},
        {"Everyone ignores player", "Todo mundo ignora você"}, {"Police ignore player", "Polícia ignora você"},
        {"Invisible", "Invisível"}, {"Opacity", "Transparência"}, {"No ragdoll", "Não cai (sem ragdoll)"},
        {"Cannot be damaged", "Não leva dano"}, {"All damage proofs", "À prova de tudo"}, {"Infinite stamina", "Fôlego infinito"},
        {"Move rate", "Velocidade de movimento"}, {"Hold move rate", "Manter a velocidade de movimento"},
        {"Freeze position", "Congelar no lugar"}, {"No gravity", "Sem gravidade"}, {"No collision", "Sem colisão (atravessa)"},
        {"Clean blood and water", "Limpar sangue e água"}, {"Stop current action (can crash in scripted scenes)", "Parar a ação atual"},
        {"Suicide", "Morrer"}, {"Launch upwards", "Lançar para cima"}, {"No gravity (entity)", "Sem gravidade (corpo)"},
        {"Accuracy", "Pontaria"}, {"Sweat", "Suor"}, {"Put out fire on player", "Apagar o fogo em você"},
        {"Only damaged by player", "Só leva dano de jogador"}, {"Change player model: model selected in SPAWN", "Virar o modelo escolhido em CRIAR"},
        {"Unlimited breath underwater", "Fôlego infinito embaixo d'água"}, {"Jump", "Pular"},
        {"Activate special ability", "Ativar a habilidade especial"}, {"Charge special ability", "Carregar a habilidade especial"},
        {"Keep special ability charged", "Habilidade especial sempre carregada"}, {"Reset special ability", "Zerar a habilidade especial"},
        {"Disable special ability", "Desligar a habilidade especial"}, {"Auto-walk forward", "Andar sozinho para a frente"},
        // ARMAS
        {"Infinite ammo (no reload)", "Munição infinita (sem recarregar)"}, {"Refill current weapon", "Encher a arma atual"},
        {"Keep current weapon full", "Arma atual sempre cheia"}, {"Fill clip of best weapon", "Encher o pente da melhor arma"},
        {"Give weapon collection", "Dar um conjunto de armas"}, {"Give the largest weapon collection", "Dar o maior conjunto de armas"},
        {"Equip weapon", "Equipar arma"}, {"Give: count", "Quantidade"}, {"Give the weapon selected above (async)", "Dar a arma escolhida"},
        {"Give every listed weapon (async)", "Dar todas as armas"}, {"Ammo type", "Tipo de munição"},
        {"Raise ammo of that type to", "Munição desse tipo"}, {"Drop current weapon", "Largar a arma atual"},
        {"Remove all ammo", "Tirar toda a munição"}, {"Hide carried weapons", "Esconder as armas"},
        {"Keep weapons when dead", "Manter as armas ao morrer"},
        // VEÍCULO
        {"Repair", "Consertar"}, {"Wash", "Lavar"}, {"Indestructible", "Indestrutível"}, {"Auto repair", "Conserto automático"},
        {"Engine running", "Motor ligado"}, {"Boost speed (m/s)", "Velocidade do impulso (m/s)"}, {"Boost", "Impulso"},
        {"Stop dead", "Parar na hora"}, {"Set on wheels", "Desvirar"}, {"Lights", "Faróis"}, {"Door locks", "Trancas"},
        {"Open all doors", "Abrir todas as portas"}, {"Close all doors", "Fechar todas as portas"},
        {"Never fall off or fly out", "Nunca cair nem voar do veículo"}, {"Invisible vehicle", "Veículo invisível"},
        {"Burst tyres", "Furar os pneus"}, {"Enter nearest vehicle", "Entrar no veículo mais perto"}, {"Explode", "Explodir"},
        {"Delete", "Apagar"}, {"Handbrake", "Freio de mão"}, {"Interior light", "Luz de dentro"}, {"Full beam", "Farol alto"},
        {"Hazard lights", "Pisca-alerta"}, {"Alarm", "Alarme"}, {"Burnout", "Cantar pneu"}, {"Fix tyres", "Consertar os pneus"},
        {"Break off doors", "Arrancar as portas"}, {"Engine power boost", "Mais potência no motor"},
        {"Top speed limit (m/s)", "Velocidade máxima (m/s)"}, {"Steering bias", "Puxar a direção"},
        {"Mark as owned, not stolen", "Marcar como seu (não roubado)"}, {"Put out fire on vehicle", "Apagar o fogo no veículo"},
        {"Normal", "Normal"}, {"Off", "Desligado"}, {"On", "Ligado"}, {"On (3)", "Ligado (3)"},
        {"None", "Nenhuma"}, {"Unlocked", "Destrancado"}, {"Locked", "Trancado"}, {"Locked for player", "Trancado para você"},
        {"Locked (player inside)", "Trancado (com você dentro)"},
        // CRIAR
        {"Category", "Categoria"}, {"Model (shvi\\trainer_models.txt)", "Modelo"}, {"(list is empty)", "(lista vazia)"}, {"Distance ahead (m)", "Distância à frente (m)"},
        {"Spawn vehicle: listed model", "Criar veículo: modelo escolhido"},
        {"Spawn vehicle: same model as mine or nearest", "Criar veículo: igual ao meu ou ao mais perto"},
        {"Add nearby vehicle models to the list", "Pôr na lista os veículos por perto"},
        {"Spawn ped: listed model", "Criar pessoa: modelo escolhido"}, {"Spawn ped: same model as nearest", "Criar pessoa: igual à mais perto"},
        {"Story character", "Personagem da história"}, {"Spawn that story character here", "Criar esse personagem aqui"},
        {"Bring the spawned character here", "Trazer o personagem criado"}, {"Despawn the spawned character", "Sumir com o personagem criado"},
        {"Spawn ped: same model as player", "Criar um clone seu"}, {"Spawn object: listed model", "Criar objeto: modelo escolhido"},
        {"Spawn object: same model as nearest", "Criar objeto: igual ao mais perto"},
        {"Delete nearby peds", "Apagar as pessoas por perto"}, {"Delete nearby vehicles", "Apagar os veículos por perto"},
        // TELEPORTE
        {"To map waypoint", "Ir ao marcador do mapa"}, {"Remove map waypoint", "Tirar o marcador do mapa"}, {"Step (m)", "Passo (m)"},
        {"Step forward", "Um passo para a frente"}, {"Step up", "Um passo para cima"}, {"Step down", "Um passo para baixo"},
        {"Slot", "Posição"}, {"Save position to slot", "Salvar a posição"}, {"Go to slot", "Ir à posição salva"},
        {"Go to X Y Z", "Ir a X Y Z"}, {"Copy current position to X Y Z", "Copiar a posição atual para X Y Z"},
        {"Go to X Y Z (engine teleport, loads the area)", "Ir a X Y Z (carregando a área)"},
        {"Cancel engine teleport", "Cancelar o teleporte"}, {"Heading (degrees)", "Direção (graus)"},
        {"No-clip (walk direction, frozen)", "No-clip (voar atravessando)"},
        // HORA
        {"Hour", "Hora"}, {"Minute", "Minuto"}, {"Forward one hour", "Uma hora para a frente"}, {"Back one hour", "Uma hora para trás"},
        {"Preset", "Horário pronto"}, {"Freeze clock", "Parar o relógio"}, {"Game speed", "Velocidade do jogo"},
        {"Hold game speed", "Manter a velocidade do jogo"}, {"Follow system clock", "Seguir o relógio do PC"},
        {"Dawn 06:00", "Amanhecer 06:00"}, {"Morning 09:00", "Manhã 09:00"}, {"Noon 12:00", "Meio-dia 12:00"},
        {"Afternoon 16:00", "Tarde 16:00"}, {"Dusk 19:30", "Anoitecer 19:30"}, {"Midnight 00:00", "Meia-noite 00:00"},
        // CLIMA
        {"Hold selected weather", "Manter o clima escolhido"}, {"Random weather", "Clima aleatório"},
        {"Clear weather override", "Voltar ao clima normal"}, {"Rain level", "Chuva"}, {"Wind speed", "Vento"},
        {"Wind direction", "Direção do vento"},
        // MUNDO
        {"Traffic density", "Quantidade de trânsito"}, {"Apply traffic density", "Aplicar o trânsito"},
        {"Pedestrian density", "Quantidade de pedestres"}, {"Apply pedestrian density", "Aplicar os pedestres"},
        {"Everyone flees from player", "Todo mundo foge de você"},
        {"Apply pedestrian density to ambient peds too", "Aplicar também às pessoas do cenário"}, {"Radius (m)", "Raio (m)"},
        {"Clear area", "Limpar a área"}, {"Kill nearby pedestrians", "Matar os pedestres por perto"},
        {"Delete nearby pedestrians", "Apagar os pedestres por perto"}, {"Stop nearby pedestrians", "Parar os pedestres por perto"},
        {"Explode nearby vehicles", "Explodir os veículos por perto"}, {"Repair nearby vehicles", "Consertar os veículos por perto"},
        {"Launch nearby vehicles", "Lançar os veículos por perto"}, {"Explosion type", "Tipo de explosão"},
        {"Explosion ahead", "Explosão à frente"}, {"Gravity level", "Gravidade"}, {"Pause game", "Pausar o jogo"},
        {"Put out fires nearby", "Apagar o fogo por perto"}, {"No random police", "Sem polícia aleatória"},
        {"No random trains", "Sem trens aleatórios"}, {"No random boats", "Sem barcos aleatórios"},
        {"Low", "Baixa"}, {"Very low", "Muito baixa"},
        // OUTROS
        {"Camera shake", "Tremer a câmera"}, {"Stop camera shake", "Parar de tremer"}, {"Clear screen effects", "Tirar os efeitos de tela"},
        {"Colour filter strength", "Força do filtro de cor"}, {"Next radio station", "Próxima rádio"},
        // rodapé do menu (ui.hpp)
        {"Enter  switch on / off", "Enter / A  liga e desliga      Backspace / B  volta"},
        {"Left / Right  change", "Setas esquerda / direita  mudam o valor"},
        {"Enter  open      Backspace  back", "Enter / A  abre      Backspace / B  volta"},
        {"Enter  run", "Enter / A  executa      Backspace / B  volta"},
    };
    return t;
}

inline std::string Pt(const std::string& s) {
    const auto& t = PtTable();
    auto it = t.find(s);
    return it == t.end() ? s : it->second;
}
inline const char* Pt(const char* s) {
    if (!s) return s;
    const auto& t = PtTable();
    auto it = t.find(s);
    return it == t.end() ? s : it->second.c_str();
}

// "Supercarros \u00b7 Emerus  0x9132..." -> "Emerus" (no menu aparece só o nome; a chave continua na lista)
inline std::string ModelName(const std::string& e) {
    std::string s = e;
    std::size_t key = s.rfind("  0x");
    if (key != std::string::npos && key > 0) s = s.substr(0, key);
    std::size_t dot = s.find(" \u00b7 ");
    if (dot != std::string::npos) s = s.substr(dot + std::strlen(" \u00b7 "));
    return Pt(s);
}

// Opções que não aparecem: só escrevem no log (não servem para quem joga) ou dependem de algo que o jogo não tem.
inline bool Hidden(const std::string& id) {
    static const std::unordered_set<std::string> h = {
        "misc.logpos", "misc.logmodel", "misc.character", "misc.probe", "misc.counts",
        "spawn.charlist", "spawn.charinfo", "player.vitalindex", "player.vitalvalue",
    };
    return h.count(id) > 0;
}

#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>  // GetModuleFileNameA (o rafa_pad.hpp já inclui do mesmo jeito)
#endif
// O port em que o menu está rodando, pela pasta do programa (o foxhound, o cool_fox e o VIctory AMD usam todos um
// victory.exe, cada um na pasta dele). Minúsculo; vazio fora do Windows.
inline std::string HostPath() {
#ifdef _WIN32
    char p[1024] = {};
    GetModuleFileNameA(nullptr, p, sizeof(p));
    std::string s = p;
    for (auto& ch : s) if (ch >= 'A' && ch <= 'Z') ch = static_cast<char>(ch - 'A' + 'a');
    return s;
#else
    return {};
#endif
}

// Antes do Refresh do trainer: o que travou o jogo fica bloqueado; o que não fez nada em jogo fica "em teste".
template <class Features>
void Adjust(Features& features) {
    // foxhound: "encher o pente" e "matar os pedestres" derrubaram o jogo nas vezes em que foram usados lá (painel, 01/12/2026)
    const bool foxhound = HostPath().find("\\foxhound\\") != std::string::npos;
    for (auto& f : features) {
        if (foxhound && (f.id == "weapon.fillclip" || f.id == "world.killpeds")) f.blocked = "derrubou o jogo no foxhound";
        // CLEAR_AREA falhou dentro do jogo e o jogo caiu em seguida (teste de 30/11/2026)
        if (f.id == "world.cleararea") f.blocked = "travou o jogo no teste";
        // apagar veículos: SET_ENTITY_AS_MISSION_ENTITY falhou dentro do jogo (teste de 30/11/2026, 03:09)
        if (f.id == "world.deletevehicles" || f.id == "spawn.deletevehicles" || f.id == "veh.delete") f.blocked = "deu erro no jogo no teste";
        // criar veículo: confirmado no jogo pelo ScriptHook VI (27/11/2026); o Menu do Rafa tenta de novo quando
        // o jogo recusa num quadro. Sai de "em teste".
        if (f.id == "spawn.vehicle" || f.id == "spawn.vehiclecopy") f.checked = "confirmado pelo ScriptHook VI";
        // chamadas sem efeito no teste (o jogo não deu as armas): ficam atrás de "Opções em teste"
        if (f.id == "weapon.collection" || f.id == "weapon.bestcollection" || f.id == "weapon.equip") f.guess = true;
        // deram erro dentro do jogo em 2 PCs cada (painel, 30/11/2026), sem derrubar o jogo: também atrás de "Opções em teste"
        if (f.id == "weapon.fillclip" || f.id == "world.killpeds") f.guess = true;
    }
}

}  // namespace rafa

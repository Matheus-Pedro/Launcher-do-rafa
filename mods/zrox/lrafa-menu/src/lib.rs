//! LDR Menu: o mod menu do Launcher do Rafa, feito no SDK do Z-ROX (GPL-3.0) a partir do trainer de exemplo
//! dele, com tudo o que ele tem e mais:
//!
//! * **Idioma**: português, inglês, espanhol ou russo, o mesmo que a pessoa escolheu no Launcher do Rafa (o
//!   launcher grava `idioma = "pt"` em `[mod]` no zrox.toml do port a cada jogo). Dá para trocar dentro do
//!   jogo (Configurações > Idioma), e "Automático" volta a seguir o launcher.
//! * **Modo Deus**: um clique liga invencível, munição e fôlego infinitos, nunca procurado, sem ragdoll e
//!   à prova de bala, fogo, explosão e queda (e desliga tudo de novo).
//! * **Teleporte**: para o waypoint, de volta para onde estava antes do último teleporte, 17 lugares prontos
//!   (os do menu do WelcomeToVice, GPL-3.0), "subir 3 m" para sair de dentro de algo, e posições salvas com
//!   nome (guardadas no store.txt do mod: ficam de um jogo para o outro).
//! * **Criar veículo** com os últimos criados no topo, e **Armas** com busca, "todas as armas", munição
//!   cheia e "tirar todas".
//! * **Nível de procurado** (0 a 6 estrelas) e nunca procurado no menu do jogador.
//! * **Roupas salvas** (Jogador > Personagem > Roupas salvas): guarda o visual inteiro de agora com nome (no
//!   store.txt do mod) para vestir de novo quando quiser; "Vestir de novo" desfaz.
//! * **Jogador**: dinheiro, coletes, polícia que ignora os crimes e até 4 guarda-costas armados que seguem, andam
//!   de carro junto e lutam (extras.rs).
//! * **Veículo**: Minha garagem (salva modelo, pintura e peças e cria de novo com o mesmo visual), pneus à prova de
//!   bala, visual aleatório e entrar no veículo mais perto.
//! * **Mundo**: velocidade do jogo e do relógio, chuva, neve, trânsito, apagar incêndios e câmera livre (Shift+F5).
//! * **Teleporte**: marcar no mapa um lugar pronto ou salvo, e Shift+F4 vai para o waypoint com o menu fechado.
//! * Um erro numa opção aparece na tela, traduzido (o Z-ROX só escreveria no zrox.log).
//!
//! F4 abre o menu; as setas (ou o teclado numérico) andam, Enter escolhe, Backspace ou Esc volta. Os atalhos
//! do trainer continuam (F5 veículo, F6 armas, F7 limpa procurado, F8 nunca procurado, F9 invencível, F10
//! companheiro, F11 objeto, F12 inspecionar, Shift+F12 o que está à frente), mais Shift+F4 (waypoint) e Shift+F5
//! (câmera livre).
//!
//! Para o relatório do launcher, o zrox.log ganha linhas `lrafa: ...` (o menu rodando e cada opção usada).

#![no_std]

extern crate alloc;

mod extras;
mod i18n;
mod util;

use alloc::string::{String, ToString};
use alloc::vec::Vec;

pub(crate) use i18n::{t, tf};
use extras::*;
use util::*;
use zrox::menu::{Event, Menu, MenuHandler, Page, Row};
use zrox::Vec3;
pub(crate) use zrox::{
    catalog, vehicle, CriminalStatus, DamageType, Entity, Error, Flow, Game, Key, Mod, Model, RelationshipLevel,
    Result, TaskId, VehicleModel, Weapon, WeaponModel,
};

/// A versão que aparece em Configurações e no zrox.log.
const VERSION: &str = env!("CARGO_PKG_VERSION");

/// How far ahead of the player the vehicle appears.
pub(crate) const SPAWN_DISTANCE_M: f32 = 5.0;
/// How far around the player `inspect` looks, and how many of each kind it lists.
pub(crate) const INSPECT_RADIUS_M: f32 = 50.0;
pub(crate) const INSPECT_EACH: usize = 5;
/// Where companions and props appear, ahead of the player.
const COMPANION_DISTANCE_M: f32 = 3.0;
const PROP_DISTANCE_M: f32 = 2.0;
/// How far to look for a vehicle to copy when no model is configured.
pub(crate) const COPY_RADIUS_M: f32 = 80.0;

zrox::register!(register);

fn register(m: &mut Mod) {
    // O idioma do launcher (zrox.toml do port). O escolhido dentro do jogo, se houver, vale por cima (on_start).
    let launcher = m.setting("idioma").unwrap_or("pt").to_string();
    i18n::set_launcher(&launcher);

    let configured: Option<Choice> = m.setting("vehicle").map(|v| {
        let v = v.trim();
        let hash = match v.strip_prefix("0x").or_else(|| v.strip_prefix("0X")) {
            Some(hex) => u64::from_str_radix(&hex.replace('_', ""), 16).ok(),
            None => v.parse::<u64>().ok(),
        };
        match hash {
            Some(h) => Choice::Hash(Model::from_hash(h)),
            None => Choice::Name(v.into()),
        }
    });
    let weapons: Vec<Weapon> = match m.setting("weapons") {
        Some(list) => list
            .split(',')
            .map(str::trim)
            .filter(|s| !s.is_empty())
            .map(|w| match w.strip_prefix("0x").map(|h| u32::from_str_radix(&h.replace('_', ""), 16)) {
                Some(Ok(hash)) => Weapon::from_hash(hash),
                _ => Weapon::from_name(w),
            })
            .collect(),
        None => Vec::new(),
    };
    let ammo = m.setting_u64("ammo").map_or(250, |a| a.min(9999) as u32);

    m.action("spawn_vehicle", Key::F5, move |g| {
        let me = g.player()?;
        if me.vehicle()?.is_some() {
            return Err(Error::Refused("already in a vehicle"));
        }
        let model = match &configured {
            Some(Choice::Hash(m)) => *m,
            Some(Choice::Name(name)) => match g.find_vehicle_models(name).first() {
                Some(v) => v.model,
                None => return Err(Error::NotFound),
            },
            None => nearest_vehicle_model(g)?,
        };
        spawn(g, model).map(|_| ())
    });

    // O que o menu, os atalhos e o Desligar dividem: a câmera livre, os guarda-costas, o "Voltar" do teleporte.
    let shared: SharedRef = SharedRef::default();
    let sh = shared.clone();
    m.action("teleport_waypoint", zrox::Chord::new(Key::F4).shift(), move |g| teleport_waypoint(g, &sh));
    let sh = shared.clone();
    m.action("free_camera", zrox::Chord::new(Key::F5).shift(), move |g| {
        let on = toggle_freecam(g, &sh)?;
        say(g, &if on {
            String::from(t("Free camera on: sticks or mouse and WASD move it; Shift+F5 or F4 > World turns it off"))
        } else {
            alloc::format!("{}: {}", t("Free camera"), on_off(false))
        });
        Ok(())
    });
    let sh = shared.clone();
    m.menu(Key::F4, LRafaMenu { shared, ..LRafaMenu::default() });
    // Desligar (a opção do menu): desfaz o que o menu mudou; o Z-ROX para os timers e fecha o menu.
    m.on_unload(move |g| {
        extras::unload(g, &sh);
        let _ = g.set_traffic_density(None);
        let _ = g.set_parked_vehicle_density(None);
        if g.player_model_changed() {
            let _ = g.restore_player_model();
        }
        let god = GOD_ON.swap(false, core::sync::atomic::Ordering::Relaxed);
        if god {
            let _ = god_mode(g, false);
        }
        if NOCLIP_ON.swap(false, core::sync::atomic::Ordering::Relaxed) {
            if let Ok(me) = g.player() {
                if !god {
                    let _ = me.set_invincible(false);
                    let _ = me.set_can_ragdoll(true);
                }
                let _ = me.set_velocity(Vec3::new(0.0, 0.0, 0.0));
            }
        }
        zrox::log!("lrafa: desligado");
        Ok(())
    });
    m.on_start(move |g| {
        i18n::apply_override(g.store().get("idioma_menu").as_deref());
        zrox::log!("lrafa: LRafa Menu {VERSION} rodando (idioma {}, launcher {})", i18n::code(), i18n::launcher_code());
        let _ = learn_outfits(g);
        g.every(5000, |g| {
            let _ = learn_outfits(g);
            Ok(Flow::Continue)
        });
        // Aviso de como abrir: 5 s depois do personagem aparecer e, se ninguém abriu, de novo aos 4 minutos.
        // O painel mostrava o LDR Menu ligado e quase ninguém abrindo (o Menu do Rafa, que avisa, tem ~55%).
        let mut in_game_ms: u64 = 0;
        let mut shown = 0u8;
        g.every(1000, move |g| {
            if EVER_OPENED.load(core::sync::atomic::Ordering::Relaxed) {
                return Ok(Flow::Stop);
            }
            if g.player().is_err() {
                return Ok(Flow::Continue);
            }
            in_game_ms += 1000;
            if shown == 0 && in_game_ms >= 5000 {
                if g.notify(t("LDR Menu ready: press F4 to open it")).is_ok() {
                    shown = 1;
                    zrox::log!("lrafa: dica mostrada");
                }
            } else if shown == 1 && in_game_ms >= 240_000 {
                let _ = g.notify(t("Tip: F4 opens the LDR Menu"));
                zrox::log!("lrafa: dica repetida");
                return Ok(Flow::Stop);
            }
            Ok(Flow::Continue)
        });
        Ok(())
    });

    let companion = m.setting("companion").and_then(parse_hash);
    m.action("spawn_companion", Key::F10, move |g| {
        let me = g.player()?;
        let at = me.ahead(COMPANION_DISTANCE_M)?;
        let model = match companion {
            Some(m) => m,
            None => match g.peds_near(at, COPY_RADIUS_M).first() {
                Some(p) => p.model()?,
                None => me.model()?,
            },
        };
        // Facing the player.
        g.spawn_ped(model, at, me.heading()? + core::f32::consts::PI)?;
        g.notify(t("Companion spawned"))
    });

    let prop = m.setting("prop").and_then(parse_hash);
    m.action("spawn_prop", Key::F11, move |g| {
        let me = g.player()?;
        let at = me.ahead(PROP_DISTANCE_M)?;
        let model = match prop {
            Some(m) => m,
            None => {
                let near = g.objects_near(at, COPY_RADIUS_M);
                near.iter().find_map(|o| o.model().ok().filter(|m| m.hash() != 0)).ok_or(Error::NotFound)?
            }
        };
        g.spawn_object_on_ground(model, at, me.heading()?)?;
        g.notify(t("Prop placed"))
    });

    m.action("give_weapons", Key::F6, move |g| {
        let me = g.player()?;
        if weapons.is_empty() {
            // sem `weapons` no zrox.toml: as armas que dá para carregar, como "Todas as armas" do menu
            let n = give_all_weapons(g, &me)?;
            say(g, &tf("{} weapons given", &[&n]));
            return Ok(());
        }
        // The last weapon given is the one drawn, so give the first one last.
        for w in weapons.iter().rev() {
            me.give_weapon(*w, ammo)?;
        }
        Ok(())
    });

    m.action("clear_wanted", Key::F7, |g| {
        g.player()?.clear_wanted_level()?;
        say(g, t("Wanted level cleared"));
        Ok(())
    });

    m.action("invincible", Key::F9, |g| {
        let me = g.player()?;
        let on = !me.is_invincible()?;
        me.set_invincible(on)?;
        zrox::log!("invincible: {}", if on { "on" } else { "off" });
        say(g, &alloc::format!("{}: {}", t("Invincible"), on_off(on)));
        Ok(())
    });

    m.action("never_wanted", Key::F8, move |g| {
        let on = g.max_wanted_level() != 0;
        g.player()?.never_wanted(on)?;
        zrox::log!("never wanted: {}", if on { "on" } else { "off" });
        say(g, &alloc::format!("{}: {}", t("Never wanted"), on_off(on)));
        Ok(())
    });

    m.action("inspect", Key::F12, inspect);
    m.action("look", zrox::Chord::new(Key::F12).shift(), look);
}

/// "Ligado" / "desligado", no idioma do menu.
pub(crate) fn on_off(on: bool) -> &'static str {
    if on {
        t("on")
    } else {
        t("off")
    }
}

/// Logs `msg` and shows it on screen.
pub(crate) fn say(g: &Game<'_>, msg: &str) {
    zrox::log!("{msg}");
    let _ = g.notify(msg);
}

/// Uma página com o título traduzido e a marca do idioma que o visual do LDR Menu lê ("\u{1}pt\u{1}...").
fn page(id: u32, title: &str, rows: Vec<Row>) -> Page {
    Page::new(id, i18n::title(title), rows)
}

/// O erro de uma opção, numa frase que a pessoa entende, no idioma do menu.
fn error_text(e: &Error) -> String {
    match e {
        Error::Refused(m) | Error::InvalidArgument(m) | Error::Unsupported(m) | Error::Failed(m) | Error::Io(m) => {
            let m: &'static str = m;
            let mut s = if i18n::known(m) {
                String::from(t(m))
            } else if matches!(e, Error::Refused(_)) {
                tf("The game refused: {}", &[&m])
            } else {
                alloc::format!("{e}")
            };
            if let Some(c) = s.get(0..1) {
                let up = c.to_uppercase();
                s.replace_range(0..1, &up);
            }
            s
        }
        Error::NotFound => t("Nothing found").into(),
        Error::NotInGame => t("Not in the game yet: wait for the player to appear").into(),
        Error::EntityGone => t("It no longer exists").into(),
        Error::ModelStreaming | Error::ModelNotLoaded => t("The model is still loading: try again").into(),
        Error::UnknownModel | Error::WrongModelKind => t("The game has no such model").into(),
        Error::UnknownWeapon => t("The game has no such weapon").into(),
        Error::Busy | Error::NotReady => t("Not ready yet: try again in a moment").into(),
        other => alloc::format!("{other}"),
    }
}

// Páginas do menu.
const MAIN: u32 = 0;
const SPAWN: u32 = 1;
const PLAYER: u32 = 2;
const VEHICLE: u32 = 3;
const WEAPONS: u32 = 4;
const WORLD: u32 = 5;
const WEATHER: u32 = 6;
const CHARACTER: u32 = 7;
const RELATIONSHIP: u32 = 8;
const CRIMINAL: u32 = 9;
const CLOTHES: u32 = 10;
const CLOTHES_PART: u32 = 11;
const TELEPORT: u32 = 12;
const TELEPORT_DELETE: u32 = 13;
const WANTED: u32 = 14;
const SETTINGS: u32 = 15;
const LANGUAGE: u32 = 16;
const TELEPORT_KNOWN: u32 = 17;
const OUTFITS: u32 = 18;
const OUTFITS_DELETE: u32 = 19;

// Linhas da página principal.
const MAIN_GOD: usize = 0;
const MAIN_PLAYER: usize = 1;
const MAIN_TELEPORT: usize = 2;
const MAIN_SPAWN: usize = 3;
const MAIN_VEHICLE: usize = 4;
const MAIN_WEAPONS: usize = 5;
const MAIN_WORLD: usize = 6;
const MAIN_SETTINGS: usize = 7;
const MAIN_UNLOAD: usize = 8;

/// Whether noclip is on (for the unload hook, which can't reach the menu's state).
static NOCLIP_ON: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
/// Se o Modo Deus está ligado (o mesmo motivo).
static GOD_ON: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
/// O menu já foi aberto nesta partida (para o aviso do F4 não aparecer à toa).
static EVER_OPENED: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);

const WORLD_TELEPORT: usize = 0;
/// World rows 1..=4: these times of day.
const TIMES: [(&str, u32); 4] = [("Morning", 8), ("Noon", 12), ("Evening", 19), ("Night", 0)];
const WORLD_FREEZE: usize = 5;
const WORLD_WEATHER: usize = 6;
const WORLD_SLOW: usize = 7;
const WORLD_CLEAR: usize = 8;
const WORLD_SKIP_MISSION: usize = 9;
const WORLD_SKIP_CHECKPOINT: usize = 10;
const WORLD_SKIP_CUTSCENE: usize = 11;
const WORLD_NO_NPCS: usize = 12;
const WORLD_LIGHTNING: usize = 13;
/// The slow-motion scale.
const SLOW: f32 = 0.3;
/// The radius "Clear area" clears, in metres.
const CLEAR_RADIUS: f32 = 60.0;
/// "No NPCs" clears this far: everything the game has loaded around the player.
const NO_NPCS_RADIUS: f32 = 500.0;
/// Rounds given with a weapon from the menu.
const MENU_AMMO: u32 = 250;

const VEHICLE_REPAIR: usize = 0;
const VEHICLE_FLIP: usize = 1;
const VEHICLE_BOOST: usize = 2;
const VEHICLE_INVINCIBLE: usize = 3;
const VEHICLE_ENGINE: usize = 4;
const VEHICLE_POWER: usize = 5;
/// The power change "More power" applies, in percent.
const POWER_PERCENT: f32 = 50.0;
/// The speed "Boost" sends the vehicle forward at, in m/s (about 180 km/h).
const BOOST_SPEED: f32 = 50.0;

const PLAYER_HEAL: usize = 0;
const PLAYER_INVINCIBLE: usize = 1;
const PLAYER_AMMO: usize = 2;
const PLAYER_STAMINA: usize = 3;
const PLAYER_RUN: usize = 4;
const PLAYER_BULLET: usize = 5;
const PLAYER_FIRE: usize = 6;
const PLAYER_EXPLOSION: usize = 7;
const PLAYER_FALL: usize = 8;
const PLAYER_RAGDOLL: usize = 9;
const PLAYER_CHARACTER: usize = 10;
const PLAYER_RELATIONSHIP: usize = 11;
const PLAYER_CRIMINAL: usize = 12;
const PLAYER_NOCLIP: usize = 13;
const PLAYER_WANTED: usize = 14;
const PLAYER_NEVER_WANTED: usize = 15;
/// Noclip speeds, m/s: normal and while sprint is held.
pub(crate) const NOCLIP_SPEED: f32 = 10.0;
pub(crate) const NOCLIP_FAST: f32 = 40.0;

// Linhas fixas do Teleporte (as posições salvas vêm depois).
const TP_WAYPOINT: usize = 0;
const TP_BACK: usize = 1;
const TP_KNOWN: usize = 2;
const TP_UP: usize = 3;
const TP_SAVE: usize = 4;
const TP_DELETE: usize = 5;
const TP_MARK: usize = 6;
const TP_FIRST_SAVED: usize = 7;

/// Os lugares prontos de Teleporte > Lugares prontos: (nome, grupo, posição onde se fica em pé). Do menu de
/// teleporte do WelcomeToVice (github.com/oliedevofc/WelcomeToVice, crates/victory-gpu/src/host/travel.rs,
/// GPL-3.0), que os achou parando em cada lugar no jogo 1.0.2.1.
#[allow(clippy::approx_constant)] // 6.28 é a altura do posto 247, não 2π
const KNOWN_PLACES: [(&str, &str, [f32; 3]); 17] = [
    ("Jason's house", "Key Lento", [-2352.71, -5522.37, 7.1]),
    ("The house's street", "Key Lento", [-2309.59, -5546.76, 3.4]),
    ("Highway", "Key Lento", [-2002.48, -5457.76, 5.8]),
    ("Drawbridge", "Key Lento", [-1532.35, -4486.43, 9.2]),
    ("Near Chuck's (guns)", "Shops and services", [-2095.52, -5523.27, 5.75]),
    ("Gas station 247 and Marbles", "Shops and services", [-2014.64, -5343.08, 6.28]),
    ("Leonida grocery", "Shops and services", [-2798.66, -6291.14, 3.95]),
    ("Coastal garage", "Shops and services", [-3089.15, -6604.13, 3.45]),
    ("Barnacle Beauties salon", "Shops and services", [-3204.99, -6678.86, 3.15]),
    ("Inked Mermaid tattoo", "Shops and services", [-2116.12, -5479.61, 5.25]),
    ("Kahuna", "Clothes", [-2173.49, -5763.25, 4.98]),
    ("Billie's", "Clothes", [-2387.2, -5856.15, 3.95]),
    ("Casa do Chinelo", "Clothes", [-2425.13, -5885.87, 3.24]),
    ("The Wonder Whale", "Clothes", [-2937.62, -6403.19, 4.35]),
    ("Leroy's", "Clothes", [-3170.41, -6654.28, 6.55]),
    ("The Rusty Anchor bar", "Others", [-2246.37, -5271.1, 4.08]),
    ("Sunrise trailer park", "Others", [-3479.25, -4490.31, 2.74]),
];
/// Quanto acima da posição em pé o jogador é posto (para não aparecer dentro do chão).
const KNOWN_LIFT: f32 = 1.0;
/// Caiu mais que isto abaixo do lugar (o chão de longe ainda não tinha carregado): põe de novo.
const KNOWN_FELL: f32 = 8.0;
/// Quantas vezes confere e põe de novo, e de quanto em quanto tempo.
const KNOWN_TRIES: u32 = 3;
const KNOWN_CHECK_MS: u64 = 1500;

/// Confere, um pouco depois de um teleporte para um lugar pronto, se o jogador não atravessou o chão (de longe,
/// o chão pode não ter carregado ainda): se caiu, põe de novo, um pouco mais alto, até [`KNOWN_TRIES`] vezes.
fn check_landed(g: &Game<'_>, to: Vec3, tries: u32) {
    g.after(KNOWN_CHECK_MS, move |g| {
        let me = g.player()?;
        let now = me.position()?;
        if now.z >= to.z - KNOWN_FELL {
            return Ok(());
        }
        let again = Vec3::new(to.x, to.y, to.z + 2.0 * (tries + 1) as f32);
        match me.vehicle()? {
            Some(v) => {
                v.set_position(again)?;
                let _ = v.set_velocity(Vec3::new(0.0, 0.0, 0.0));
            }
            None => me.teleport(again)?,
        }
        zrox::log!("lrafa: lugar pronto: caiu abaixo do chão, posto de novo ({})", tries + 1);
        if tries + 1 < KNOWN_TRIES {
            check_landed(g, to, tries + 1);
        }
        Ok(())
    });
}
/// Quantas posições dá para salvar.
const MAX_SAVED: usize = 30;

// Linhas fixas de Armas (a lista de armas vem depois).
const WEAPONS_ALL: usize = 0;
const WEAPONS_FILL: usize = 1;
const WEAPONS_REMOVE: usize = 2;
const WEAPONS_FIRST: usize = 3;

// Configurações.
const SETTINGS_LANGUAGE: usize = 0;
/// As linhas da página de idioma: Automático e os quatro idiomas.
const LANGUAGES: [(&str, &str); 4] = [("pt", "Português"), ("en", "English"), ("es", "Español"), ("ru", "Русский")];

// Linhas fixas de Roupas salvas (as roupas vêm depois).
const OUT_SAVE: usize = 0;
const OUT_DELETE: usize = 1;
const OUT_FIRST: usize = 2;
/// Quantas roupas dá para salvar.
const MAX_OUTFITS: usize = 30;

/// Quantos veículos recentes aparecem no topo de Criar veículo.
const RECENT_VEHICLES: usize = 5;

/// Unnamed worn parts known to be clothing (most people's clothes have no item name).
pub(crate) const KNOWN_CLOTHING: [(u32, &str); 2] = [(0x016A_3A89, "Shorts"), (0xD4E2_C10D, "Shirt")];
/// Characters for the Character page: the name shown and the ped model.
pub(crate) const CHARACTERS: [(&str, Model); 3] = [
    ("Jason", Model::from_hash(0xFBF1_DAE4_1545_B75D)),
    ("Lucia", Model::from_hash(0x6B13_B6B4_3F95_9856)),
    ("Mandy", Model::from_hash(0x9546_0BFD_B390_7738)),
];
/// The sprint multiplier of "Fast run".
const FAST_RUN: f32 = 1.5;

/// O LDR Menu: o estado do que está ligado e das listas na tela.
#[derive(Default)]
struct LRafaMenu {
    /// Every vehicle model, read when the picker first opens.
    vehicles: Vec<VehicleModel>,
    /// The models on the picker page, in row order.
    listed: Vec<Model>,
    /// Every weapon the game has, read when the weapons page first opens.
    all_weapons: Vec<WeaponModel>,
    /// The weapons on the weapons page after the fixed rows, in row order.
    weapons: Vec<Weapon>,
    /// The weather types on the weather page after "Natural", in row order.
    weathers: Vec<u32>,
    /// Whether "Skip checkpoint on fail" is enabled.
    skip_checkpoint: bool,
    /// Periodic re-apply task while `skip_checkpoint` is enabled (mission scripts reload on retry).
    skip_task: Option<TaskId>,
    /// Fixed Jason & Lucia relationship level, if pinned.
    fixed_relationship: Option<RelationshipLevel>,
    /// Periodic re-apply task while `fixed_relationship` is set.
    relationship_task: Option<TaskId>,
    /// Fixed criminal profile (temperament) level, if pinned.
    fixed_criminal: Option<CriminalStatus>,
    /// Periodic re-apply task while `fixed_criminal` is set.
    criminal_task: Option<TaskId>,
    /// The noclip mover while noclip is on.
    noclip_task: Option<TaskId>,
    /// Invincible and can-ragdoll as they were before noclip.
    noclip_restore: Option<(bool, bool)>,
    /// What the player wore before clothes were first taken off ("Put clothes back").
    clothes_before: Option<zrox::appearance::Outfit>,
    /// The clothing items on the Clothes page, in row order.
    clothes_listed: Vec<u32>,
    /// How many of `clothes_listed` are clothing (the rest are unnamed parts).
    clothes_named: usize,
    /// The unnamed part whose page is open.
    part_selected: Option<u32>,
    /// Whether "No NPCs" is on.
    no_npcs: bool,
    /// Periodic clearing of the people around the player while `no_npcs` is on.
    no_npcs_task: Option<TaskId>,
    /// Modo Deus ligado.
    god: bool,
    /// Reaplica o Modo Deus de tempos em tempos (uma missão ou o jogo pode desfazer partes dele).
    god_task: Option<TaskId>,
    /// O que o menu divide com os atalhos e o Desligar (o "Voltar" do teleporte, a câmera livre, os guarda-costas).
    shared: SharedRef,
    /// As escolhas do Mundo (velocidade do relógio, chuva, neve, trânsito).
    world: WorldChoices,
}

/// Liga ou desliga tudo do Modo Deus no jogador.
fn god_mode(g: &Game<'_>, on: bool) -> Result<()> {
    let me = g.player()?;
    me.set_invincible(on)?;
    let _ = me.set_infinite_ammo(on);
    let _ = me.set_infinite_stamina(on);
    let _ = me.set_can_ragdoll(!on);
    for d in [DamageType::BULLET, DamageType::FIRE, DamageType::EXPLOSION, DamageType::FALL] {
        let _ = me.set_proof(d, on);
    }
    let _ = me.never_wanted(on);
    Ok(())
}

/// Dá todas as armas que o jogador pode carregar, com munição. Quantas deu.
fn give_all_weapons(g: &Game<'_>, me: &zrox::Player<'_>) -> Result<usize> {
    let mut n = 0;
    for w in g.weapons() {
        if me.has_weapon(w.weapon).unwrap_or(false) || !me.can_take_weapon(w.weapon).unwrap_or(false) {
            continue;
        }
        if me.give_weapon(w.weapon, MENU_AMMO).is_ok() {
            n += 1;
        }
    }
    Ok(n)
}

/// As posições salvas: (nome, posição, direção), na ordem em que foram salvas.
fn saved_places(g: &Game<'_>) -> Vec<(String, Vec3, f32)> {
    let count = g.store().get_i64("lugares").unwrap_or(0).max(0) as usize;
    let mut list = Vec::new();
    for n in 1..=count.min(MAX_SAVED) {
        let Some(v) = g.store().get(&alloc::format!("lugar.{n}")) else { continue };
        // nome|x,y,z|direção
        let mut it = v.rsplitn(3, '|');
        let (Some(h), Some(p), Some(name)) = (it.next(), it.next(), it.next()) else { continue };
        let (Some(pos), Ok(h)) = (zrox::storage::parse_vec3(p), h.parse::<f32>()) else { continue };
        list.push((name.to_string(), pos, h));
    }
    list
}

/// Grava a lista de posições salvas (por cima da que havia).
fn store_places(g: &Game<'_>, list: &[(String, Vec3, f32)]) -> Result<()> {
    let old = g.store().get_i64("lugares").unwrap_or(0).max(0) as usize;
    for (i, (name, pos, h)) in list.iter().enumerate() {
        let clean: String = name.chars().filter(|c| *c != '|' && *c != '\n' && *c != '\r').take(40).collect();
        g.store().set(&alloc::format!("lugar.{}", i + 1), alloc::format!("{clean}|{}|{h}", zrox::storage::format_vec3(*pos)))?;
    }
    for n in list.len() + 1..=old {
        let _ = g.store().remove(&alloc::format!("lugar.{n}"));
    }
    g.store().set("lugares", list.len())
}

/// Uma roupa salva: o nome, o modelo de quem a vestia e as peças (`hash:variante,...`, como em `item_list`).
type SavedOutfit = (String, Model, String);

/// As roupas salvas, na ordem em que foram salvas.
fn saved_outfits(g: &Game<'_>) -> Vec<SavedOutfit> {
    let count = g.store().get_i64("roupas").unwrap_or(0).max(0) as usize;
    let mut list = Vec::new();
    for n in 1..=count.min(MAX_OUTFITS) {
        let Some(v) = g.store().get(&alloc::format!("roupa.{n}")) else { continue };
        // nome|modelo|peças
        let mut it = v.rsplitn(3, '|');
        let (Some(items), Some(m), Some(name)) = (it.next(), it.next(), it.next()) else { continue };
        let Ok(m) = u64::from_str_radix(m, 16) else { continue };
        if items.is_empty() {
            continue;
        }
        list.push((name.to_string(), Model::from_hash(m), items.to_string()));
    }
    list
}

/// Grava a lista de roupas salvas (por cima da que havia).
fn store_outfits(g: &Game<'_>, list: &[SavedOutfit]) -> Result<()> {
    let old = g.store().get_i64("roupas").unwrap_or(0).max(0) as usize;
    for (i, (name, model, items)) in list.iter().enumerate() {
        let clean: String = name.chars().filter(|c| *c != '|' && *c != '\n' && *c != '\r').take(40).collect();
        g.store().set(&alloc::format!("roupa.{}", i + 1), alloc::format!("{clean}|{:016x}|{items}", model.hash()))?;
    }
    for n in list.len() + 1..=old {
        let _ = g.store().remove(&alloc::format!("roupa.{n}"));
    }
    g.store().set("roupas", list.len())
}

/// O nome do personagem da história com este modelo, se for um deles.
fn character_name(model: Model) -> Option<&'static str> {
    CHARACTERS.iter().find(|(_, m)| *m == model).map(|(name, _)| *name)
}

/// Os últimos veículos criados pelo menu (hash do modelo), o mais novo primeiro.
fn recent_vehicles(g: &Game<'_>) -> Vec<Model> {
    g.store()
        .get("recentes")
        .map(|v| v.split(',').filter_map(|h| u64::from_str_radix(h.trim(), 16).ok()).map(Model::from_hash).collect())
        .unwrap_or_default()
}

/// Põe `model` no topo dos recentes.
fn remember_vehicle(g: &Game<'_>, model: Model) {
    let mut list = recent_vehicles(g);
    list.retain(|m| *m != model);
    list.insert(0, model);
    list.truncate(RECENT_VEHICLES);
    let text = list.iter().map(|m| alloc::format!("{:x}", m.hash())).collect::<Vec<_>>().join(",");
    let _ = g.store().set("recentes", text);
}

/// Leva o jogador (ou o veículo em que ele está) para `to`, guardando de onde saiu para o "Voltar".
fn teleport_to(g: &Game<'_>, back: &mut Option<(Vec3, f32)>, to: Vec3, heading: Option<f32>) -> Result<()> {
    let me = g.player()?;
    let from = (me.position()?, me.heading()?);
    match me.vehicle()? {
        Some(v) => {
            v.set_position(to)?;
            if let Some(h) = heading {
                let _ = v.set_heading(h);
            }
            let _ = v.set_velocity(Vec3::new(0.0, 0.0, 0.0));
        }
        None => {
            me.teleport(to)?;
            if let Some(h) = heading {
                let _ = me.set_heading(h);
            }
        }
    }
    *back = Some(from);
    Ok(())
}

impl LRafaMenu {
    /// A página principal.
    fn main_page(&self) -> Page {
        page(
            MAIN,
            "LDR Menu",
            alloc::vec![
                Row::toggle(t("God mode"), self.god)
                    .description(t("Invincible, infinite ammo and stamina, never wanted, no ragdoll and every proof, in one click.")),
                Row::submenu(t("Player")).description(t("Health, invincibility, ammo, stamina, speed, proofs, wanted level, character.")),
                Row::submenu(t("Teleport")).description(t("Waypoint, back to where you were, ready-made places and your saved places.")),
                Row::submenu(t("Spawn vehicle")).description(t("Pick a vehicle to spawn next to you (the latest ones on top).")),
                Row::submenu(t("Vehicle")).description(t("Repair, flip, boost, invincibility.")),
                Row::submenu(t("Weapons")).description(t("Every weapon, full ammo, or pick one to carry.")),
                Row::submenu(t("World")).description(t("Time, weather, slow motion, missions and cutscenes.")),
                Row::submenu(t("Settings")).detail(i18n::name()).description(t("Menu language (follows the Launcher do Rafa).")),
                Row::action(t("Turn off LDR Menu"))
                    .description(t("Switches everything off and stops the menu until the game is opened again.")),
            ],
        )
    }

    /// Fills the picker with the vehicles matching `query` (with nothing typed, the recent ones first).
    fn list(&mut self, g: &Game<'_>, query: &str) -> Vec<Row> {
        let mut rows = Vec::new();
        self.listed.clear();
        if query.trim().is_empty() {
            for m in recent_vehicles(g) {
                if let Some(v) = self.vehicles.iter().find(|v| v.model == m) {
                    let name = if v.name.is_empty() { v.label() } else { v.name.clone() };
                    rows.push(Row::action(name).detail(t("recent")).description(t("One of the last vehicles you spawned.")));
                    self.listed.push(m);
                }
            }
        }
        for v in catalog::search(&self.vehicles, query) {
            let name = if v.name.is_empty() { v.label() } else { v.name.clone() };
            rows.push(Row::action(name).detail(v.make.clone()));
            self.listed.push(v.model);
        }
        rows
    }

    /// As linhas de Armas: as fixas e as armas que batem com `query`.
    fn weapon_rows(&mut self, g: &Game<'_>, query: &str) -> Result<Vec<Row>> {
        let me = g.player()?;
        let mut rows = alloc::vec![
            Row::action(t("All weapons")).description(t("Gives every weapon you can carry, with ammo.")),
            Row::action(t("Full ammo")).description(t("Fills the ammo of every weapon you have.")),
            Row::action(t("Remove all weapons")).description(t("Takes away every weapon you carry.")),
        ];
        self.weapons.clear();
        for w in catalog::search_weapons(&self.all_weapons, query) {
            let has = me.has_weapon(w.weapon).unwrap_or(false);
            if !has && !me.can_take_weapon(w.weapon).unwrap_or(false) {
                continue;
            }
            self.weapons.push(w.weapon);
            rows.push(Row::action(w.label()).detail(if has { String::from(t("have")) } else { w.group.clone() }));
        }
        Ok(rows)
    }

    /// The player page, showing what is on now.
    fn player_page(&self, g: &Game<'_>) -> Result<Page> {
        let me = g.player()?;
        let rel_desc = match self.fixed_relationship {
            Some(lvl) => tf("Fixed at {}.", &[&lvl.label()]),
            None => String::from(t("Fix Jason & Lucia's relationship level (1-4).")),
        };
        let crim_desc = match self.fixed_criminal {
            Some(st) => tf("Fixed at {}.", &[&st.label()]),
            None => String::from(t("Fix Jason & Lucia's criminal profile (1-4).")),
        };
        let wanted = me.wanted_level().unwrap_or(0);
        Ok(page(
            PLAYER,
            "Player",
            alloc::vec![
                Row::action(t("Heal")).description(t("Full health; gets you up if you're down.")),
                Row::toggle(t("Invincible"), me.is_invincible()?).description(t("You take no damage from anything.")),
                Row::toggle(t("Infinite ammo"), me.has_infinite_ammo()).description(t("No reloading, and ammo never runs out.")),
                Row::toggle(t("Infinite stamina"), me.has_infinite_stamina()?).description(t("Sprint and swim without tiring.")),
                Row::toggle(t("Fast run"), me.run_speed() > 1.0).description(t("Sprint half again as fast.")),
                Row::toggle(t("Bulletproof"), me.is_proof(DamageType::BULLET)?).description(t("Guns don't hurt you.")),
                Row::toggle(t("Fireproof"), me.is_proof(DamageType::FIRE)?).description(t("Fire doesn't hurt you.")),
                Row::toggle(t("Explosion-proof"), me.is_proof(DamageType::EXPLOSION)?).description(t("Explosions don't hurt you.")),
                Row::toggle(t("No fall damage"), me.is_proof(DamageType::FALL)?).description(t("Falls don't hurt you.")),
                Row::toggle(t("No ragdoll"), !me.can_ragdoll()?).description(t("You stay on your feet when hit.")),
                Row::submenu(t("Character")).description(if g.player_model_changed() {
                    t("Playing as someone else.")
                } else {
                    t("Play as another character.")
                }),
                Row::submenu(t("Relationship status")).description(rel_desc),
                Row::submenu(t("Criminal status")).description(crim_desc),
                Row::toggle(t("Noclip"), self.noclip_task.is_some())
                    .description(t("Fly through walls where the camera looks. Sprint: faster. Jump: up. Crouch: down.")),
                Row::submenu(t("Wanted level")).detail(stars(wanted)).description(t("Set the stars from 0 to 6.")),
                Row::toggle(t("Never wanted"), g.max_wanted_level() == 0)
                    .description(t("No wanted level: the police ignore your crimes.")),
            ]
            .into_iter()
            .chain(player_rows(g, &self.shared))
            .collect(),
        ))
    }

    fn relationship_rows(&self) -> Vec<Row> {
        let mut rows = alloc::vec![Row::action(t("Natural"))
            .detail(if self.fixed_relationship.is_none() { t("active") } else { "" })
            .description(t("Relationship changes naturally."))];
        for level in RelationshipLevel::ALL {
            rows.push(Row::action(level.label()).detail(if self.fixed_relationship == Some(level) { t("fixed") } else { "" }));
        }
        rows
    }

    fn criminal_rows(&self) -> Vec<Row> {
        let mut rows = alloc::vec![Row::action(t("Natural"))
            .detail(if self.fixed_criminal.is_none() { t("active") } else { "" })
            .description(t("Criminal profile changes naturally."))];
        for status in CriminalStatus::ALL {
            rows.push(Row::action(status.label()).detail(if self.fixed_criminal == Some(status) { t("fixed") } else { "" }));
        }
        rows
    }

    /// The vehicle page, showing what is on now.
    fn vehicle_page(g: &Game<'_>) -> Page {
        let invincible = with_vehicle(g, |v| v.is_invincible()).unwrap_or(false);
        let engine = with_vehicle(g, |v| v.is_engine_on()).unwrap_or(false);
        let power = with_vehicle(g, |v| v.power_percent()).unwrap_or(0.0) > 0.0;
        page(
            VEHICLE,
            "Vehicle",
            alloc::vec![
                Row::action(t("Repair & clean")).description(t("Fixes and washes the vehicle you're in (or the one next to you).")),
                Row::action(t("Flip upright")).description(t("Puts it back on its wheels.")),
                Row::action(t("Boost")).description(t("Shoots it forward.")),
                Row::toggle(t("Invincible vehicle"), invincible).description(t("The vehicle you're in (or the one next to you) takes no damage.")),
                Row::toggle(t("Engine"), engine).description(t("Starts or stops the engine; a stopped engine stays off.")),
                Row::toggle(t("More power"), power).description(t("Half again the top speed and pull.")),
            ]
            .into_iter()
            .chain(vehicle_rows(g))
            .collect(),
        )
    }

    /// Everything the player wears: named clothing first, then the unnamed parts (most people's
    /// clothes are unnamed, like their head and body), each one selectable to take it off.
    fn clothes_page(&mut self, g: &Game<'_>) -> Result<Page> {
        let me = g.player()?;
        let clothes = worn_clothes(g, &me)?;
        let o = zrox::appearance::Outfit::of(g, &me)?;
        let all = o.items(g);
        o.release(g);
        self.clothes_listed = clothes.iter().map(|(h, _)| *h).collect();
        self.clothes_named = clothes.len();
        let mut rows: Vec<Row> =
            clothes.into_iter().map(|(_, name)| Row::action(name).description(t("Clothing: select to take it off."))).collect();
        let mut part = 0;
        for i in all {
            if self.clothes_listed.contains(&i.hash) {
                continue;
            }
            let hair = g.item_info(zrox::Item::from_hash(i.hash)).is_some_and(|info| info.kind == ITEM_KIND_HAIR);
            part += 1;
            self.clothes_listed.push(i.hash);
            let (label, what) = if hair {
                (tf("Hair {}", &[&alloc::format!("{:08x}", i.hash)]), t("Hair."))
            } else {
                (
                    tf("Part {} ({})", &[&part, &alloc::format!("{:08x}", i.hash)]),
                    t("Unnamed part: clothes, head or body. Take it off to see; Put clothes back undoes it."),
                )
            };
            rows.push(Row::action(label).description(what));
        }
        if rows.is_empty() {
            rows.push(Row::action(t("(nothing)")).description(t("Nothing worn.")));
        }
        Ok(page(CLOTHES, "Clothes", rows))
    }

    /// The world page, showing what is on now.
    fn world_page(&self, g: &Game<'_>) -> Page {
        let (h, m) = g.clock();
        let mut rows = alloc::vec![Row::action(t("Teleport to waypoint")).description(t("Takes you to the waypoint on your map."))];
        for (name, hour) in TIMES {
            rows.push(Row::action(t(name)).detail(alloc::format!("{hour}:00")));
        }
        rows.push(Row::toggle(t("Freeze time"), g.is_clock_frozen()).description(tf("Now {}.", &[&alloc::format!("{h}:{m:02}")])));
        rows.push(Row::submenu(t("Weather")));
        rows.push(Row::toggle(t("Slow motion"), g.slow_motion().is_some()));
        rows.push(Row::action(t("Clear area")).description(t("Removes the traffic and people around you.")));
        rows.push(Row::action(t("Skip mission")).description(t("Passes and skips the current story mission.")));
        rows.push(
            Row::toggle(t("Skip checkpoint on fail"), self.skip_checkpoint)
                .description(t("Always show Skip Checkpoint (X) on the mission fail screen.")),
        );
        rows.push(Row::action(t("Skip cutscene")).description(t("Skips the current cutscene.")));
        rows.push(
            Row::toggle(t("No NPCs"), self.no_npcs)
                .description(t("No traffic, no parked cars, and the people around you keep being removed.")),
        );
        rows.push(Row::action(t("Lightning")).description(t("A lightning flash in the sky.")));
        rows.extend(world_rows(g, &self.world, &self.shared));
        page(WORLD, "World", rows)
    }

    /// A página de Teleporte.
    fn teleport_page(&self, g: &Game<'_>) -> Page {
        let mut rows = alloc::vec![
            Row::action(t("To the waypoint")).description(t("Takes you (and your vehicle) to the waypoint on your map.")),
            Row::action(t("Back to where I was"))
                .detail(if self.shared.borrow().back.is_some() { "" } else { "—" })
                .description(t("Goes back to where you were before the last teleport.")),
            Row::submenu(t("Ready-made places")).description(t("Houses, shops and clothing stores of Key Lento, one click away.")),
            Row::action(t("Up 3 m")).description(t("To get out of a hole or from inside something.")),
            Row::action(t("Save this place")).description(t("Saves where you are now, with a name, to come back any time.")),
            Row::submenu(t("Delete a saved place")).description(t("Pick one of the saved places to delete it.")),
            Row::submenu(t("Mark on the map")).description(t("Marks a ready-made or saved place on your map, with the route, to go there on your own.")),
        ];
        let places = saved_places(g);
        if places.is_empty() {
            rows.push(Row::action(t("(no saved places)")).description(t("Use Save this place to add one.")));
        }
        for (name, pos, _) in places {
            rows.push(Row::action(name).detail(alloc::format!("{:.0}, {:.0}", pos.x, pos.y)).description(t("Teleports you here.")));
        }
        page(TELEPORT, "Teleport", rows)
    }

    /// A página dos lugares prontos.
    fn known_page() -> Page {
        let rows = KNOWN_PLACES
            .iter()
            .map(|&(name, group, _)| Row::action(t(name)).detail(t(group)).description(t("Teleports you here.")))
            .collect();
        page(TELEPORT_KNOWN, "Ready-made places", rows)
    }

    /// A página de apagar posições salvas.
    fn delete_page(g: &Game<'_>) -> Page {
        let mut rows: Vec<Row> = saved_places(g)
            .into_iter()
            .map(|(name, _, _)| Row::action(name).detail(t("delete")).description(t("Select to delete this saved place.")))
            .collect();
        if rows.is_empty() {
            rows.push(Row::action(t("(no saved places)")));
        }
        page(TELEPORT_DELETE, "Delete a saved place", rows)
    }

    /// A página de Roupas salvas.
    fn outfits_page(g: &Game<'_>) -> Page {
        let mut rows = alloc::vec![
            Row::action(t("Save what I'm wearing")).description(t("Saves your whole look now (clothes, hair and all), with a name, to wear again any time.")),
            Row::submenu(t("Delete a saved outfit")).description(t("Pick one of the saved outfits to delete it.")),
        ];
        let list = saved_outfits(g);
        if list.is_empty() {
            rows.push(Row::action(t("(no saved outfits)")).description(t("Use Save what I'm wearing to add one.")));
        }
        for (name, model, _) in list {
            rows.push(Row::action(name).detail(character_name(model).unwrap_or("")).description(t("Wear this outfit. Put clothes back undoes it.")));
        }
        page(OUTFITS, "Saved outfits", rows)
    }

    /// A página de apagar roupas salvas.
    fn outfits_delete_page(g: &Game<'_>) -> Page {
        let mut rows: Vec<Row> = saved_outfits(g)
            .into_iter()
            .map(|(name, _, _)| Row::action(name).detail(t("delete")).description(t("Select to delete this saved outfit.")))
            .collect();
        if rows.is_empty() {
            rows.push(Row::action(t("(no saved outfits)")));
        }
        page(OUTFITS_DELETE, "Delete a saved outfit", rows)
    }

    /// A página de nível de procurado.
    fn wanted_page(g: &Game<'_>) -> Result<Page> {
        let now = g.player()?.wanted_level().unwrap_or(0);
        let rows = (0..=6u32)
            .map(|n| {
                let label = if n == 0 { String::from(t("No stars")) } else { tf(if n == 1 { "{} star" } else { "{} stars" }, &[&n]) };
                Row::action(label).detail(if n == now { alloc::format!("{}  {}", stars(n), t("now")) } else { stars(n) })
            })
            .collect();
        Ok(page(WANTED, "Wanted level", rows))
    }

    /// Configurações.
    fn settings_page() -> Page {
        page(
            SETTINGS,
            "Settings",
            alloc::vec![
                Row::submenu(t("Language")).detail(i18n::name()).description(if i18n::is_auto() {
                    t("Following the language of the Launcher do Rafa.")
                } else {
                    t("Chosen here in the game (Automatic follows the launcher again).")
                }),
                Row::action(alloc::format!("LDR Menu {VERSION}"))
                    .detail("Launcher do Rafa")
                    .description(t("Made on the Z-ROX SDK (GPL-3.0). F4 opens and closes the menu.")),
            ],
        )
    }

    /// A página de idioma.
    fn language_page() -> Page {
        let auto = i18n::is_auto();
        let mut rows = alloc::vec![Row::action(t("Automatic"))
            .detail(if auto { alloc::format!("{} ✓", i18n::launcher_name()) } else { String::from(i18n::launcher_name()) })
            .description(t("The language chosen in the Launcher do Rafa."))];
        for (code, name) in LANGUAGES {
            rows.push(Row::action(name).detail(if !auto && i18n::code() == code { "✓" } else { "" }));
        }
        page(LANGUAGE, "Language", rows)
    }
}

/// "★★★☆☆☆" para `n` estrelas de 6.
fn stars(n: u32) -> String {
    let n = n.min(6) as usize;
    let mut s = String::new();
    for i in 0..6 {
        s.push(if i < n { '★' } else { '☆' });
    }
    s
}

/// How close a vehicle has to be for the Vehicle page to work on it with the player on foot.
const NEAR_VEHICLE_M: f32 = 10.0;

/// Runs `f` on the vehicle the player is in or, on foot, the closest one within
/// [`NEAR_VEHICLE_M`]. The panel showed "you're not in a vehicle" as the menu's most common error
/// (02-03/12: repair, flip, boost... picked right after getting out): now they work on the one
/// beside you. With none near, the same refusal.
fn with_vehicle<T>(g: &Game<'_>, f: impl FnOnce(&zrox::Vehicle<'_>) -> Result<T>) -> Result<T> {
    let me = g.player()?;
    if let Some(v) = me.vehicle()? {
        return f(&v);
    }
    let v = g.closest_vehicle(NEAR_VEHICLE_M).map_err(|_| Error::Refused("you're not in a vehicle"))?;
    f(&v)
}

impl MenuHandler for LRafaMenu {
    fn open(&mut self, g: &Game<'_>) -> Result<Page> {
        EVER_OPENED.store(true, core::sync::atomic::Ordering::Relaxed);
        // o Modo Deus pode ter sido desfeito pelo jogo (morte, troca de personagem): o menu mostra como está
        if self.god {
            if let Ok(me) = g.player() {
                if !me.is_invincible().unwrap_or(true) {
                    let _ = god_mode(g, true);
                }
            }
        }
        Ok(self.main_page())
    }

    fn event(&mut self, g: &Game<'_>, menu: &mut Menu, event: Event) -> Result<()> {
        let (page_id, row) = match event {
            Event::Selected { page, row } | Event::Toggled { page, row, .. } => (page, row),
            Event::Search { page, .. } => (page, usize::MAX),
            _ => (u32::MAX, 0),
        };
        if row != usize::MAX && page_id != u32::MAX {
            zrox::log!("lrafa: opcao {page_id}.{row}");
        }
        // Um erro aparece na tela, traduzido (o Z-ROX só o escreveria no zrox.log).
        if let Err(e) = self.handle(g, menu, event) {
            zrox::log!("lrafa: erro {page_id}.{row}: {e}");
            say(g, &error_text(&e));
            // um toggle que falhou volta a mostrar o que de fato está valendo
            if let Some(p) = menu.page() {
                if p.id == page_id {
                    let fresh = match page_id {
                        PLAYER => self.player_page(g).ok(),
                        VEHICLE => Some(Self::vehicle_page(g)),
                        WORLD => Some(self.world_page(g)),
                        MAIN => Some(self.main_page()),
                        _ => None,
                    };
                    if let (Some(fresh), Some(p)) = (fresh, menu.page_mut()) {
                        p.set_rows(fresh.rows);
                    }
                }
            }
        }
        Ok(())
    }
}

impl LRafaMenu {
    fn handle(&mut self, g: &Game<'_>, menu: &mut Menu, event: Event) -> Result<()> {
        // as linhas e páginas do LDR Menu 1.1 (extras.rs)
        if self.extra(g, menu, &event)? {
            return Ok(());
        }
        match event {
            // ---- página principal
            Event::Toggled { page: MAIN, row: MAIN_GOD, on } => {
                if let Some(id) = self.god_task.take() {
                    g.cancel(id);
                }
                god_mode(g, on)?;
                self.god = on;
                GOD_ON.store(on, core::sync::atomic::Ordering::Relaxed);
                if on {
                    // de 3 em 3 s: a morte, uma missão ou a troca de personagem desfazem o Modo Deus (o procurado não
                    // conta: a pessoa pode ter escolhido estrelas no menu de propósito)
                    self.god_task = Some(g.every(3000, |g| {
                        if let Ok(me) = g.player() {
                            if !me.is_invincible().unwrap_or(true) {
                                let _ = god_mode(g, true);
                            }
                        }
                        Ok(Flow::Continue)
                    }));
                }
                say(g, &alloc::format!("{}: {}", t("God mode"), on_off(on)));
            }
            Event::Selected { page: MAIN, row: MAIN_PLAYER } => menu.push(self.player_page(g)?),
            Event::Selected { page: MAIN, row: MAIN_TELEPORT } => menu.push(self.teleport_page(g)),
            Event::Selected { page: MAIN, row: MAIN_SPAWN } => {
                if self.vehicles.is_empty() {
                    self.vehicles = g.vehicle_models();
                }
                let rows = self.list(g, "");
                menu.push(page(SPAWN, "Spawn vehicle", rows).with_search());
            }
            Event::Selected { page: MAIN, row: MAIN_VEHICLE } => menu.push(Self::vehicle_page(g)),
            Event::Selected { page: MAIN, row: MAIN_WEAPONS } => {
                if self.all_weapons.is_empty() {
                    self.all_weapons = g.weapons();
                }
                let rows = self.weapon_rows(g, "")?;
                menu.push(page(WEAPONS, "Weapons", rows).with_search());
            }
            Event::Selected { page: MAIN, row: MAIN_WORLD } => menu.push(self.world_page(g)),
            Event::Selected { page: MAIN, row: MAIN_SETTINGS } => menu.push(Self::settings_page()),
            Event::Selected { page: MAIN, row: MAIN_UNLOAD } => {
                say(g, t("LDR Menu turned off: it comes back the next time you open the game"));
                g.unload_mod();
            }

            // ---- configurações e idioma
            Event::Selected { page: SETTINGS, row: SETTINGS_LANGUAGE } => menu.push(Self::language_page()),
            Event::Selected { page: LANGUAGE, row } => {
                let code = if row == 0 { None } else { LANGUAGES.get(row - 1).map(|(c, _)| *c) };
                match code {
                    None => {
                        let _ = g.store().remove("idioma_menu");
                        i18n::apply_override(None);
                    }
                    Some(c) => {
                        g.store().set("idioma_menu", c)?;
                        i18n::apply_override(Some(c));
                    }
                }
                zrox::log!("lrafa: idioma {} ({})", i18n::code(), if i18n::is_auto() { "launcher" } else { "escolhido no jogo" });
                // refaz as páginas abertas no idioma novo: principal > configurações > idioma
                menu.close();
                menu.open(self.main_page());
                menu.push(Self::settings_page());
                menu.push(Self::language_page());
                say(g, &tf("Language: {}", &[&i18n::name()]));
            }

            // ---- teleporte
            Event::Selected { page: TELEPORT, row: TP_WAYPOINT } | Event::Selected { page: WORLD, row: WORLD_TELEPORT } => {
                teleport_waypoint(g, &self.shared)?;
            }
            Event::Selected { page: TELEPORT, row: TP_BACK } => {
                let back = self.shared.borrow().back;
                let Some((pos, h)) = back else {
                    say(g, t("No teleport to undo yet"));
                    return Ok(());
                };
                teleport_to(g, &mut self.shared.borrow_mut().back, pos, Some(h))?;
                say(g, t("Back to where you were"));
                let p = self.teleport_page(g);
                if let Some(cur) = menu.page_mut() {
                    *cur = p;
                }
            }
            Event::Selected { page: TELEPORT, row: TP_SAVE } => {
                let places = saved_places(g);
                if places.len() >= MAX_SAVED {
                    say(g, &tf("You already have {} saved places: delete one first", &[&MAX_SAVED]));
                    return Ok(());
                }
                let me = g.player()?;
                let (pos, h) = (me.position()?, me.heading()?);
                let suggestion = tf("Place {}", &[&(places.len() + 1)]);
                let initial = suggestion.clone();
                // a caixa de texto só aparece com o menu fechado
                menu.close();
                g.ask_text(&i18n::title("Name of the place"), &initial, move |g, name| {
                    let Some(name) = name else {
                        say(g, t("Place not saved"));
                        return Ok(());
                    };
                    let name = if name.trim().is_empty() { suggestion } else { String::from(name.trim()) };
                    let mut places = saved_places(g);
                    places.push((name.clone(), pos, h));
                    store_places(g, &places)?;
                    zrox::log!("lrafa: lugar salvo ({} no total)", places.len());
                    say(g, &tf("Saved: {} (F4 > Teleport)", &[&name]));
                    Ok(())
                })?;
            }
            Event::Selected { page: TELEPORT, row: TP_DELETE } => menu.push(Self::delete_page(g)),
            Event::Selected { page: TELEPORT, row: TP_KNOWN } => menu.push(Self::known_page()),
            Event::Selected { page: TELEPORT, row: TP_UP } => {
                let me = g.player()?;
                let (pos, h) = (me.position()?, me.heading()?);
                teleport_to(g, &mut self.shared.borrow_mut().back, Vec3::new(pos.x, pos.y, pos.z + 3.0), Some(h))?;
                say(g, t("Up 3 m"));
            }
            Event::Selected { page: TELEPORT_KNOWN, row } => {
                if let Some(&(name, _, [x, y, z])) = KNOWN_PLACES.get(row) {
                    let to = Vec3::new(x, y, z + KNOWN_LIFT);
                    teleport_to(g, &mut self.shared.borrow_mut().back, to, None)?;
                    check_landed(g, to, 0);
                    say(g, &tf("Teleported to {}", &[&t(name)]));
                }
            }
            Event::Selected { page: TELEPORT, row } if row >= TP_FIRST_SAVED => {
                let places = saved_places(g);
                if let Some((name, pos, h)) = places.get(row - TP_FIRST_SAVED).cloned() {
                    teleport_to(g, &mut self.shared.borrow_mut().back, pos, Some(h))?;
                    say(g, &tf("Teleported to {}", &[&name]));
                }
            }
            Event::Selected { page: TELEPORT_DELETE, row } => {
                let mut places = saved_places(g);
                if row < places.len() {
                    let (name, _, _) = places.remove(row);
                    store_places(g, &places)?;
                    say(g, &tf("Deleted: {}", &[&name]));
                    let p = Self::delete_page(g);
                    if let Some(cur) = menu.page_mut() {
                        *cur = p;
                    }
                }
            }

            // ---- mundo
            Event::Selected { page: WORLD, row } if (1..=TIMES.len()).contains(&row) => {
                let (name, hour) = TIMES[row - 1];
                g.set_clock(hour, 0)?;
                say(g, &alloc::format!("{} ({hour}:00)", t(name)));
            }
            Event::Toggled { page: WORLD, row: WORLD_FREEZE, on } => {
                g.freeze_clock(on);
                say(g, &alloc::format!("{}: {}", t("Freeze time"), on_off(on)));
            }
            Event::Toggled { page: WORLD, row: WORLD_SLOW, on } => {
                g.set_slow_motion(on.then_some(SLOW))?;
                say(g, &alloc::format!("{}: {}", t("Slow motion"), on_off(on)));
            }
            Event::Selected { page: WORLD, row: WORLD_CLEAR } => {
                let (vehicles, people) = g.clear_area(CLEAR_RADIUS)?;
                say(g, &tf("Cleared {} vehicles and {} people", &[&vehicles, &people]));
            }
            Event::Toggled { page: WORLD, row: WORLD_NO_NPCS, on } => {
                if let Some(id) = self.no_npcs_task.take() {
                    g.cancel(id);
                }
                self.no_npcs = on;
                let density = if on { Some(0.0) } else { None };
                g.set_traffic_density(density)?;
                g.set_parked_vehicle_density(density)?;
                if on {
                    let _ = g.clear_area(NO_NPCS_RADIUS);
                    self.no_npcs_task = Some(g.every(250, |g| {
                        let _ = g.set_traffic_density(Some(0.0));
                        let _ = g.set_parked_vehicle_density(Some(0.0));
                        let _ = g.clear_area(NO_NPCS_RADIUS);
                        Ok(Flow::Continue)
                    }));
                }
                say(g, &alloc::format!("{}: {}", t("No NPCs"), on_off(on)));
            }
            Event::Selected { page: WORLD, row: WORLD_SKIP_MISSION } => {
                if g.skip_mission()? {
                    say(g, t("Skipping mission..."));
                } else {
                    say(g, t("No active mission to skip"));
                }
            }
            Event::Toggled { page: WORLD, row: WORLD_SKIP_CHECKPOINT, on } => {
                if let Some(id) = self.skip_task.take() {
                    g.cancel(id);
                }
                let applied = g.set_always_offer_skip_checkpoint(on)?;
                self.skip_checkpoint = on;
                if on {
                    self.skip_task = Some(g.every(2000, |g| {
                        let _ = g.set_always_offer_skip_checkpoint(true);
                        Ok(Flow::Continue)
                    }));
                    if applied {
                        say(g, &alloc::format!("{}: {}", t("Skip checkpoint on fail"), on_off(true)));
                    } else {
                        say(g, t("Skip checkpoint on fail: on (waiting for a mission)"));
                    }
                } else {
                    say(g, &alloc::format!("{}: {}", t("Skip checkpoint on fail"), on_off(false)));
                }
            }
            Event::Selected { page: WORLD, row: WORLD_SKIP_CUTSCENE } => {
                if g.skip_cutscene()? {
                    say(g, t("Skipped cutscene"));
                } else {
                    say(g, t("No skippable cutscene"));
                }
            }
            Event::Selected { page: WORLD, row: WORLD_LIGHTNING } => {
                g.lightning_flash();
                say(g, t("Lightning!"));
            }
            Event::Selected { page: WORLD, row: WORLD_WEATHER } => {
                // The named types: the rest are the game's regional and scripted variants.
                let types: Vec<_> = g.weather_types().into_iter().filter(|&(_, name)| !name.is_empty()).collect();
                let held = g.held_weather();
                self.weathers = types.iter().map(|&(h, _)| h).collect();
                let mut rows = alloc::vec![Row::action(t("Natural")).description(t("The weather changes by itself."))];
                rows.extend(types.iter().map(|&(h, name)| {
                    let label = if name.is_empty() { alloc::format!("{h:#010x}") } else { name.into() };
                    Row::action(label).detail(if held == Some(h) { t("current") } else { "" })
                }));
                menu.push(page(WEATHER, "Weather", rows));
            }
            Event::Selected { page: WEATHER, row: 0 } => {
                g.clear_weather();
                say(g, &alloc::format!("{}: {}", t("Weather"), t("natural")));
            }
            Event::Selected { page: WEATHER, row } => {
                if let Some(&h) = self.weathers.get(row - 1) {
                    g.set_weather(h)?;
                    let name = menu.page().and_then(|p| p.rows.get(row)).map(|r| r.label.clone()).unwrap_or_default();
                    say(g, &alloc::format!("{}: {name}", t("Weather")));
                }
            }

            // ---- armas
            Event::Search { page: WEAPONS, text } => {
                let rows = self.weapon_rows(g, &text)?;
                if let Some(page) = menu.page_mut() {
                    page.set_rows(rows);
                }
            }
            Event::Selected { page: WEAPONS, row: WEAPONS_ALL } => {
                let me = g.player()?;
                let n = give_all_weapons(g, &me)?;
                say(g, &tf("{} weapons given", &[&n]));
            }
            Event::Selected { page: WEAPONS, row: WEAPONS_FILL } => {
                let me = g.player()?;
                let mut n = 0;
                for w in g.weapons() {
                    if me.has_weapon(w.weapon).unwrap_or(false) {
                        if let Ok(max) = me.max_ammo(w.weapon) {
                            if me.set_ammo(w.weapon, max).is_ok() {
                                n += 1;
                            }
                        }
                        let _ = me.fill_clip(w.weapon);
                    }
                }
                say(g, &tf("Ammo full ({} weapons)", &[&n]));
            }
            Event::Selected { page: WEAPONS, row: WEAPONS_REMOVE } => {
                let n = g.player()?.remove_all_weapons()?;
                say(g, &tf("{} weapons removed", &[&n]));
            }
            Event::Selected { page: WEAPONS, row } => {
                if let Some(&w) = self.weapons.get(row - WEAPONS_FIRST) {
                    let name = menu.page().and_then(|p| p.rows.get(row)).map(|r| r.label.clone()).unwrap_or_default();
                    // algumas da lista o jogo não deixa carregar (o inventário recusa): um aviso, e não um erro
                    match g.player()?.give_weapon(w, MENU_AMMO) {
                        Ok(()) => say(g, &tf("{}: {} rounds", &[&name, &MENU_AMMO])),
                        Err(Error::Refused(_)) => say(g, &tf("{} can't be carried right now", &[&name])),
                        Err(e) => return Err(e),
                    }
                }
            }

            // ---- veículo
            Event::Selected { page: VEHICLE, row } => {
                let what = with_vehicle(g, |v| match row {
                    VEHICLE_REPAIR => {
                        v.repair()?;
                        let _ = v.set_dirt(0.0);
                        Ok(t("Repaired"))
                    }
                    VEHICLE_FLIP => v.flip_upright().map(|_| t("Flipped upright")),
                    VEHICLE_BOOST => v.boost(BOOST_SPEED).map(|_| t("Boost")),
                    _ => Ok(""),
                })?;
                if !what.is_empty() {
                    say(g, what);
                }
            }
            Event::Toggled { page: VEHICLE, row: VEHICLE_POWER, on } => {
                with_vehicle(g, |v| v.set_power_percent(if on { POWER_PERCENT } else { 0.0 }))?;
                say(g, &alloc::format!("{}: {}", t("More power"), on_off(on)));
            }
            Event::Toggled { page: VEHICLE, row: VEHICLE_ENGINE, on } => {
                with_vehicle(g, |v| v.set_engine_on(on, true, !on))?;
                say(g, &alloc::format!("{}: {}", t("Engine"), on_off(on)));
            }
            Event::Toggled { page: VEHICLE, row: VEHICLE_INVINCIBLE, on } => {
                with_vehicle(g, |v| v.set_invincible(on))?;
                say(g, &alloc::format!("{}: {}", t("Invincible vehicle"), on_off(on)));
            }

            // ---- criar veículo
            Event::Search { page: SPAWN, text } => {
                let rows = self.list(g, &text);
                if let Some(page) = menu.page_mut() {
                    page.set_rows(rows);
                }
            }
            Event::Selected { page: SPAWN, row } => {
                if let Some(&model) = self.listed.get(row) {
                    let name = menu.page().and_then(|p| p.rows.get(row)).map(|r| r.label.clone()).unwrap_or_default();
                    remember_vehicle(g, model);
                    zrox::log!("lrafa: veiculo {:016x}", model.hash());
                    // A timer step: if the model has to stream in first, it runs again until it is.
                    g.after(0, move |g| {
                        if spawn(g, model)?.is_some() {
                            say(g, &tf("{} spawned", &[&name]));
                        }
                        Ok(())
                    });
                }
            }

            // ---- jogador
            Event::Selected { page: PLAYER, row: PLAYER_CHARACTER } => menu.push(character_page(g)),
            Event::Selected { page: PLAYER, row: PLAYER_RELATIONSHIP } => {
                menu.push(page(RELATIONSHIP, "Relationship status", self.relationship_rows()));
            }
            Event::Selected { page: PLAYER, row: PLAYER_CRIMINAL } => {
                menu.push(page(CRIMINAL, "Criminal status", self.criminal_rows()));
            }
            Event::Selected { page: PLAYER, row: PLAYER_WANTED } => menu.push(Self::wanted_page(g)?),
            Event::Toggled { page: PLAYER, row: PLAYER_NEVER_WANTED, on } => {
                g.player()?.never_wanted(on)?;
                zrox::log!("never wanted: {}", if on { "on" } else { "off" });
                say(g, &alloc::format!("{}: {}", t("Never wanted"), on_off(on)));
            }
            Event::Selected { page: WANTED, row } => {
                let me = g.player()?;
                let level = row as u32;
                if level > 0 && g.max_wanted_level() == 0 {
                    // "nunca procurado" segura em 0: desliga para as estrelas aparecerem
                    me.never_wanted(false)?;
                }
                if level == 0 {
                    me.clear_wanted_level()?;
                } else {
                    me.set_wanted_level(level)?;
                }
                say(g, &if level == 0 { String::from(t("Wanted level cleared")) } else { tf("Wanted level: {}", &[&stars(level)]) });
                let p = Self::wanted_page(g)?;
                if let Some(cur) = menu.page_mut() {
                    *cur = p;
                }
            }
            Event::Selected { page: RELATIONSHIP, row: 0 } => {
                if let Some(id) = self.relationship_task.take() {
                    g.cancel(id);
                }
                self.fixed_relationship = None;
                let rows = self.relationship_rows();
                if let Some(page) = menu.page_mut() {
                    page.set_rows(rows);
                }
                say(g, t("Relationship: natural"));
            }
            Event::Selected { page: RELATIONSHIP, row } => {
                if let Some(&level) = RelationshipLevel::ALL.get(row - 1) {
                    if let Some(id) = self.relationship_task.take() {
                        g.cancel(id);
                    }
                    g.set_relationship_level(level)?;
                    self.fixed_relationship = Some(level);
                    self.relationship_task = Some(g.every(2000, move |g| {
                        let _ = g.set_relationship_level(level);
                        Ok(Flow::Continue)
                    }));
                    let rows = self.relationship_rows();
                    if let Some(page) = menu.page_mut() {
                        page.set_rows(rows);
                    }
                    say(g, &tf("Relationship: {} (fixed)", &[&level.label()]));
                }
            }
            Event::Selected { page: CRIMINAL, row: 0 } => {
                if let Some(id) = self.criminal_task.take() {
                    g.cancel(id);
                }
                self.fixed_criminal = None;
                let rows = self.criminal_rows();
                if let Some(page) = menu.page_mut() {
                    page.set_rows(rows);
                }
                say(g, t("Criminal status: natural"));
            }
            Event::Selected { page: CRIMINAL, row } => {
                if let Some(&status) = CriminalStatus::ALL.get(row - 1) {
                    if let Some(id) = self.criminal_task.take() {
                        g.cancel(id);
                    }
                    g.set_criminal_status(status)?;
                    self.fixed_criminal = Some(status);
                    self.criminal_task = Some(g.every(2000, move |g| {
                        let _ = g.set_criminal_status(status);
                        Ok(Flow::Continue)
                    }));
                    let rows = self.criminal_rows();
                    if let Some(page) = menu.page_mut() {
                        page.set_rows(rows);
                    }
                    say(g, &tf("Criminal status: {} (fixed)", &[&status.label()]));
                }
            }
            Event::Selected { page: CHARACTER, row } if row == CHARACTERS.len() + 4 => menu.push(Self::outfits_page(g)),
            Event::Selected { page: OUTFITS, row: OUT_SAVE } => {
                let list = saved_outfits(g);
                if list.len() >= MAX_OUTFITS {
                    say(g, &tf("You already have {} saved outfits: delete one first", &[&MAX_OUTFITS]));
                    return Ok(());
                }
                let me = g.player()?;
                let model = me.model()?;
                let o = zrox::appearance::Outfit::of(g, &me)?;
                let items = o.items(g);
                o.release(g);
                if items.is_empty() {
                    say(g, t("Nothing worn."));
                    return Ok(());
                }
                let pieces = item_list(&items);
                let suggestion = match character_name(model) {
                    Some(who) => tf("{}'s outfit {}", &[&who, &(list.len() + 1)]),
                    None => tf("Outfit {}", &[&(list.len() + 1)]),
                };
                let initial = suggestion.clone();
                // a caixa de texto só aparece com o menu fechado
                menu.close();
                g.ask_text(&i18n::title("Name of the outfit"), &initial, move |g, name| {
                    let Some(name) = name else {
                        say(g, t("Outfit not saved"));
                        return Ok(());
                    };
                    let name = if name.trim().is_empty() { suggestion } else { String::from(name.trim()) };
                    let mut list = saved_outfits(g);
                    list.push((name.clone(), model, pieces));
                    store_outfits(g, &list)?;
                    zrox::log!("lrafa: roupa salva ({} peças, {} no total)", items.len(), list.len());
                    say(g, &tf("Saved: {} (F4 > Player > Character > Saved outfits)", &[&name]));
                    Ok(())
                })?;
            }
            Event::Selected { page: OUTFITS, row: OUT_DELETE } => menu.push(Self::outfits_delete_page(g)),
            Event::Selected { page: OUTFITS, row } if row >= OUT_FIRST => {
                let Some((name, model, pieces)) = saved_outfits(g).get(row - OUT_FIRST).cloned() else { return Ok(()) };
                let me = g.player()?;
                let now = me.model()?;
                let Some(outfit) = outfit_from_list(g, &pieces) else {
                    // as peças são do corpo de outro personagem: o jogo não as aceita neste
                    let msg = match character_name(model) {
                        Some(who) if now != model => tf("This outfit is {}'s: it doesn't fit this character", &[&who]),
                        _ => String::from(t("This outfit doesn't fit this character")),
                    };
                    say(g, &msg);
                    return Ok(());
                };
                // o Vestir de novo desfaz (volta ao que estava antes da primeira troca)
                if self.clothes_before.is_none() {
                    self.clothes_before = zrox::appearance::Outfit::of(g, &me).ok();
                }
                zrox::log!("lrafa: vestindo roupa salva {} (modelo {:016x}, agora {:016x})", row - OUT_FIRST + 1, model.hash(), now.hash());
                let r = outfit.apply(g, &me, move |g, r| {
                    match &r {
                        Ok(()) => say(g, &tf("Wearing: {}", &[&name])),
                        Err(e) => say(g, &tf("Couldn't wear the outfit: {}", &[&error_text(e)])),
                    }
                    outfit.release(g);
                    Ok(())
                });
                if let Err(e) = r {
                    outfit.release(g);
                    return Err(e);
                }
            }
            Event::Selected { page: OUTFITS_DELETE, row } => {
                let mut list = saved_outfits(g);
                if row < list.len() {
                    let (name, _, _) = list.remove(row);
                    store_outfits(g, &list)?;
                    say(g, &tf("Deleted: {}", &[&name]));
                    let p = Self::outfits_delete_page(g);
                    if let Some(cur) = menu.page_mut() {
                        *cur = p;
                    }
                }
            }
            Event::Selected { page: CHARACTER, row } if row == CHARACTERS.len() + 5 => {
                let (name, items) = save_nearest_person(g)?;
                say(g, &tf("Saved as {} ({} items)", &[&name, &items]));
                if let Some(p) = menu.page_mut() {
                    *p = character_page(g);
                }
            }
            Event::Selected { page: CHARACTER, row } if row >= CHARACTERS.len() + 6 => {
                let n = row - (CHARACTERS.len() + 6) + 1;
                let Some((model, list)) = saved_person(g, n) else { return Ok(()) };
                g.after(0, move |g| {
                    g.set_player_model(model)?;
                    let name = tf("Person {}", &[&n]);
                    say(g, &tf("Playing as {}", &[&name]));
                    dress(g, &name, Some(list.clone()), true)
                });
            }
            Event::Selected { page: CHARACTER, row } if row == CHARACTERS.len() + 1 => {
                let me = g.player()?;
                let clothes = worn_clothes(g, &me)?;
                if clothes.is_empty() {
                    say(g, t("No clothes to take off"));
                    return Ok(());
                }
                if self.clothes_before.is_none() {
                    self.clothes_before = zrox::appearance::Outfit::of(g, &me).ok();
                }
                // One piece at a time: several taken off in the same frame can leave one on (the top
                // stayed). Each step takes off what is still on, until nothing is or 40 steps passed.
                let mut steps = 0;
                let mut tries: Vec<(u32, u32)> = Vec::new();
                g.every(250, move |g| {
                    steps += 1;
                    let me = g.player()?;
                    let left = worn_clothes(g, &me)?;
                    let tried = |h: u32| tries.iter().find(|(t, _)| *t == h).map_or(0, |(_, n)| *n);
                    let Some((hash, name)) = left.iter().find(|(h, _)| tried(*h) < 3) else {
                        say(g, if left.is_empty() { t("Clothes off") } else { t("Clothes off (some pieces wouldn't come off)") });
                        return Ok(Flow::Stop);
                    };
                    match tries.iter_mut().find(|(t, _)| t == hash) {
                        Some((_, n)) => *n += 1,
                        None => tries.push((*hash, 1)),
                    }
                    let kind = g.item_info(zrox::Item::from_hash(*hash)).map_or(0, |i| i.kind);
                    zrox::log!("clothes: {name} is kind {kind:08x}");
                    if let Err(e) = me.take_off(*hash) {
                        zrox::log!("clothes: {name}: {e}");
                    } else {
                        zrox::log!("clothes: took off {name}");
                    }
                    Ok(if steps >= 40 { Flow::Stop } else { Flow::Continue })
                });
            }
            Event::Selected { page: CHARACTER, row } if row == CHARACTERS.len() + 2 => {
                let Some(outfit) = self.clothes_before.take() else {
                    say(g, t("Nothing to put back"));
                    return Ok(());
                };
                let me = g.player()?;
                let r = outfit.apply(g, &me, move |g, r| {
                    match &r {
                        Ok(()) => say(g, t("Clothes back on")),
                        Err(e) => say(g, &tf("Couldn't put clothes back: {}", &[&error_text(e)])),
                    }
                    outfit.release(g);
                    Ok(())
                });
                if let Err(e) = r {
                    outfit.release(g);
                    return Err(e);
                }
            }
            Event::Selected { page: CHARACTER, row } if row == CHARACTERS.len() + 3 => {
                let page = self.clothes_page(g)?;
                menu.push(page);
            }
            Event::Selected { page: CLOTHES, row } if row >= self.clothes_named => {
                if let Some(&hash) = self.clothes_listed.get(row) {
                    self.part_selected = Some(hash);
                    menu.push(page(
                        CLOTHES_PART,
                        "Part",
                        alloc::vec![
                            Row::action(t("Take it off")).description(t("Put clothes back undoes it.")),
                            Row::action(t("Remember as clothing"))
                                .description(t("Take off all clothes takes it off from now on, on everyone wearing it.")),
                        ],
                    ));
                }
            }
            Event::Selected { page: CLOTHES_PART, row } => {
                let Some(hash) = self.part_selected else { return Ok(()) };
                let me = g.player()?;
                if row == 0 {
                    if self.clothes_before.is_none() {
                        self.clothes_before = zrox::appearance::Outfit::of(g, &me).ok();
                    }
                    me.take_off(hash)?;
                    zrox::log!("clothes: took off part {hash:08x} (model {:016x})", me.model().map_or(0, |m| m.hash()));
                } else {
                    let mut list = learned_clothing(g);
                    if !list.contains(&hash) {
                        list.push(hash);
                        let text = list.iter().map(|h| alloc::format!("{h:08x}")).collect::<Vec<_>>().join(",");
                        g.store().set("clothing", text)?;
                    }
                    zrox::log!("clothes: part {hash:08x} remembered as clothing");
                    say(g, t("Remembered as clothing"));
                }
                menu.pop();
                let page = self.clothes_page(g)?;
                if let Some(p) = menu.page_mut() {
                    *p = page;
                }
            }
            Event::Selected { page: CLOTHES, row } => {
                if let Some(&hash) = self.clothes_listed.get(row) {
                    let me = g.player()?;
                    if self.clothes_before.is_none() {
                        self.clothes_before = zrox::appearance::Outfit::of(g, &me).ok();
                    }
                    me.take_off(hash)?;
                    zrox::log!("clothes: took off part {hash:08x} (model {:016x})", me.model().map_or(0, |m| m.hash()));
                    let page = self.clothes_page(g)?;
                    if let Some(p) = menu.page_mut() {
                        *p = page;
                    }
                }
            }
            Event::Selected { page: CHARACTER, row } => match CHARACTERS.get(row) {
                Some(&(name, model)) => {
                    // The model may need to stream in first: retried until it is.
                    g.after(0, move |g| {
                        let _ = learn_outfits(g);
                        g.set_player_model(model)?;
                        say(g, &tf("Playing as {}", &[&name]));
                        dress_switched(g, name, model)
                    });
                }
                None => {
                    // sem ter trocado de personagem, o jogo respondia "nada encontrado" (o 3º erro mais comum)
                    if !g.player_model_changed() {
                        say(g, t("You're already playing as yourself"));
                        return Ok(());
                    }
                    g.restore_player_model()?;
                    say(g, t("Back to yourself"));
                }
            },
            Event::Selected { page: PLAYER, row: PLAYER_HEAL } => {
                g.player()?.heal()?;
                say(g, t("Healed"));
            }
            Event::Toggled { page: PLAYER, row: PLAYER_NOCLIP, on } => {
                if let Some(id) = self.noclip_task.take() {
                    g.cancel(id);
                }
                let me = g.player()?;
                if on {
                    if self.noclip_restore.is_none() {
                        self.noclip_restore = Some((me.is_invincible()?, me.can_ragdoll()?));
                    }
                    me.set_invincible(true)?;
                    me.set_can_ragdoll(false)?;
                    NOCLIP_ON.store(true, core::sync::atomic::Ordering::Relaxed);
                    let mut last = g.now_ms();
                    self.noclip_task = Some(g.every(1, move |g| {
                        let _ = noclip_step(g, &mut last);
                        Ok(Flow::Continue)
                    }));
                } else {
                    NOCLIP_ON.store(false, core::sync::atomic::Ordering::Relaxed);
                    if let Some((invincible, ragdoll)) = self.noclip_restore.take() {
                        // com o Modo Deus ligado, continua invencível
                        me.set_invincible(invincible || self.god)?;
                        me.set_can_ragdoll(ragdoll && !self.god)?;
                    }
                    let _ = me.set_velocity(Vec3::new(0.0, 0.0, 0.0));
                }
                say(g, &alloc::format!("{}: {}", t("Noclip"), on_off(on)));
            }
            Event::Toggled { page: PLAYER, row, on } => {
                let me = g.player()?;
                let what = match row {
                    PLAYER_INVINCIBLE => me.set_invincible(on).map(|_| "Invincible"),
                    PLAYER_AMMO => me.set_infinite_ammo(on).map(|_| "Infinite ammo"),
                    PLAYER_STAMINA => me.set_infinite_stamina(on).map(|_| "Infinite stamina"),
                    PLAYER_RUN => me.set_run_speed(if on { FAST_RUN } else { 1.0 }).map(|_| "Fast run"),
                    PLAYER_BULLET => me.set_proof(DamageType::BULLET, on).map(|_| "Bulletproof"),
                    PLAYER_FIRE => me.set_proof(DamageType::FIRE, on).map(|_| "Fireproof"),
                    PLAYER_EXPLOSION => me.set_proof(DamageType::EXPLOSION, on).map(|_| "Explosion-proof"),
                    PLAYER_FALL => me.set_proof(DamageType::FALL, on).map(|_| "No fall damage"),
                    PLAYER_RAGDOLL => me.set_can_ragdoll(!on).map(|_| "No ragdoll"),
                    _ => return Ok(()),
                }?;
                say(g, &alloc::format!("{}: {}", t(what), on_off(on)));
            }
            _ => {}
        }
        Ok(())
    }
}

/// The Character page: the story characters, yourself, clothes, and the people saved with
/// "Save the person nearest me".
fn character_page(g: &Game<'_>) -> Page {
    let mut rows: Vec<Row> = CHARACTERS.iter().map(|&(name, _)| Row::action(name)).collect();
    rows.push(Row::action(t("Yourself")).description(t("Back to your own character.")));
    rows.push(Row::action(t("Take off all clothes")).description(t("Takes off every piece of clothing; head, hair and body stay.")));
    rows.push(Row::action(t("Put clothes back")).description(t("Wear again what you had on before taking clothes off.")));
    rows.push(Row::submenu(t("Clothes")).description(t("Every piece you wear, by name: select one to take it off.")));
    rows.push(Row::submenu(t("Saved outfits")).description(t("Save what you're wearing with a name and wear it again later.")));
    rows.push(Row::action(t("Save the person nearest me")).description(t("Copies the closest person (within 15 m): model and full look.")));
    let count = g.store().get("people").and_then(|v| v.parse::<usize>().ok()).unwrap_or(0);
    for n in 1..=count {
        rows.push(Row::action(tf("Person {}", &[&n])).description(t("Become this saved person, looking exactly as saved.")));
    }
    page(CHARACTER, "Character", rows)
}

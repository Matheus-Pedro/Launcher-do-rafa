//! O que o LDR Menu 1.1 ganhou (ideias vindas do menyoo-dx12, MIT, refeitas no SDK do Z-ROX, sem gancho novo no
//! jogo): dinheiro, colete, polícia que ignora crimes, guarda-costas, garagem de veículos salvos, pneus à prova de
//! bala, visual aleatório e entrar no veículo mais perto, velocidade do jogo e do relógio, chuva, neve, trânsito,
//! apagar incêndios, câmera livre, marcar lugares no mapa e o teleporte ao waypoint com o menu fechado.
//!
//! Tudo o que vale para os atalhos e para o `on_unload` (a câmera livre, os guarda-costas, o "Voltar" do teleporte)
//! fica em [`Shared`], que o menu e os atalhos dividem.

use alloc::rc::Rc;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::cell::RefCell;

use zrox::controls;
use zrox::menu::{Event, Menu, Page, Row};
use zrox::{Camera, CameraView, Flow, Formation, Gait, RelationshipGroup, ScriptHandle, TaskId, Vec3};

use crate::*;

// ---------------------------------------------------------------------------------------------------------------
// Estado dividido entre o menu, os atalhos e o on_unload.

/// A câmera livre ligada.
pub(crate) struct FreeCam {
    cam: Camera,
    view: CameraView,
    task: TaskId,
    /// Onde o personagem fica parado enquanto a câmera voa.
    anchor: Vec3,
}

#[derive(Default)]
pub(crate) struct Shared {
    /// Onde a pessoa estava antes do último teleporte (posição e direção).
    pub back: Option<(Vec3, f32)>,
    pub cam: Option<FreeCam>,
    pub guards: Vec<ScriptHandle>,
    pub squad: Option<TaskId>,
}

pub(crate) type SharedRef = Rc<RefCell<Shared>>;

/// Desfaz o que só existe enquanto o menu roda (Desligar o LDR Menu).
pub(crate) fn unload(g: &Game<'_>, sh: &SharedRef) {
    let _ = stop_freecam(g, sh, false);
    dismiss_guards(g, sh, true);
    let _ = g.set_rain_level(None);
    let _ = g.set_snow_level(None);
    g.reset_minute_length();
    let _ = g.set_slow_motion(None);
    if let Ok(me) = g.player() {
        let _ = me.set_ignored_by_police(false);
    }
}

// ---------------------------------------------------------------------------------------------------------------
// Páginas e linhas novas.

pub(crate) const MONEY: u32 = 20;
pub(crate) const GUARDS: u32 = 21;
pub(crate) const GARAGE: u32 = 22;
pub(crate) const GARAGE_DELETE: u32 = 23;
pub(crate) const GAME_SPEED: u32 = 24;
pub(crate) const CLOCK_SPEED: u32 = 25;
pub(crate) const RAIN: u32 = 26;
pub(crate) const SNOW: u32 = 27;
pub(crate) const TRAFFIC: u32 = 28;
pub(crate) const MAP_MARK: u32 = 29;

// Jogador (depois das linhas que já havia).
pub(crate) const PLAYER_MONEY: usize = 16;
pub(crate) const PLAYER_ARMOUR: usize = 17;
pub(crate) const PLAYER_POLICE: usize = 18;
pub(crate) const PLAYER_GUARDS: usize = 19;

// Veículo.
pub(crate) const VEHICLE_TYRES: usize = 6;
pub(crate) const VEHICLE_LOOK: usize = 7;
pub(crate) const VEHICLE_ENTER: usize = 8;
pub(crate) const VEHICLE_GARAGE: usize = 9;

// Mundo.
pub(crate) const WORLD_SPEED: usize = 14;
pub(crate) const WORLD_CLOCK: usize = 15;
pub(crate) const WORLD_RAIN: usize = 16;
pub(crate) const WORLD_SNOW: usize = 17;
pub(crate) const WORLD_TRAFFIC: usize = 18;
pub(crate) const WORLD_FIRES: usize = 19;
pub(crate) const WORLD_FREECAM: usize = 20;

/// As quantias de Dinheiro.
const CASH: [u32; 4] = [1_000, 10_000, 100_000, 1_000_000];
/// Coletes dados de uma vez (vão para o inventário; a pessoa veste por lá).
const ARMOUR: u32 = 5;

/// Guarda-costas: quantos, espaço na formação, raio em que defendem, munição e vida.
const MAX_GUARDS: usize = 4;
const GUARD_SPACING_M: f32 = 2.0;
const GUARD_DEFEND_M: f32 = 40.0;
const GUARD_AMMO: u32 = 9999;
const GUARD_HEALTH: i32 = 500;
const GUARD_ACCURACY: u32 = 70;

/// Garagem.
const MAX_GARAGE: usize = 30;
const GARAGE_SAVE: usize = 0;
const GARAGE_DEL: usize = 1;
const GARAGE_FIRST: usize = 2;
/// Quanto espera o carro criado aparecer antes de pôr o visual salvo, e quantas vezes tenta.
const STYLE_WAIT_MS: u64 = 700;
const STYLE_TRIES: u32 = 6;

/// "Entrar no veículo mais perto": até onde procura.
const ENTER_RADIUS_M: f32 = 40.0;
/// "Apagar incêndios": o raio.
const FIRES_RADIUS_M: f32 = 120.0;

/// Velocidade do jogo: (nome, escala; None = normal).
const SPEEDS: [(&str, Option<f32>); 5] =
    [("Normal", None), ("75%", Some(0.75)), ("50%", Some(0.5)), ("25%", Some(0.25)), ("10%", Some(0.1))];
/// Velocidade do relógio: (nome, ms por minuto do jogo; o padrão do jogo é zrox::world::DEFAULT_MINUTE_MS).
const CLOCKS: [(&str, u32); 5] = [
    ("Normal", zrox::world::DEFAULT_MINUTE_MS),
    ("Twice as slow", zrox::world::DEFAULT_MINUTE_MS * 2),
    ("Twice as fast", zrox::world::DEFAULT_MINUTE_MS / 2),
    ("10 times as fast", zrox::world::DEFAULT_MINUTE_MS / 10),
    ("One hour per minute", 1000),
];
/// Chuva e neve: (nome, nível; None = o clima decide).
const RAINS: [(&str, Option<f32>); 4] = [("Natural", None), ("None", Some(0.0)), ("Light", Some(0.3)), ("Heavy", Some(1.0))];
const SNOWS: [(&str, Option<f32>); 4] = [("Natural", None), ("None", Some(0.0)), ("A little", Some(0.4)), ("A lot", Some(1.0))];
/// Trânsito (o jogo só deixa diminuir): (nome, densidade; None = a do jogo).
const TRAFFICS: [(&str, Option<f32>); 4] = [("Natural", None), ("Half", Some(0.5)), ("Little", Some(0.2)), ("None", Some(0.0))];

/// Câmera livre: de quanto em quanto tempo lê os controles, velocidades (m/s e rad/s) e zona morta.
const CAM_TICK_MS: u64 = 16;
const CAM_SPEED: f32 = 8.0;
const CAM_FAST: f32 = 30.0;
const CAM_TURN: f32 = 2.0;
const CAM_DEAD: f32 = 0.12;
/// O personagem andou mais que isto da âncora com a câmera ligada: volta para ela.
const CAM_PIN_M: f32 = 0.5;

/// As escolhas do Mundo que o jogo não diz de volta (para o ✓ das páginas).
#[derive(Default)]
pub(crate) struct WorldChoices {
    pub clock: usize,
    pub rain: usize,
    pub snow: usize,
    pub traffic: usize,
}

fn mark(on: bool) -> &'static str {
    if on {
        "✓"
    } else {
        ""
    }
}

/// "$10.000" (vírgula em inglês, espaço em russo): o jogo usa dólar.
#[allow(clippy::manual_is_multiple_of)] // is_multiple_of é do Rust 1.87
fn money(n: u32) -> String {
    let sep = match i18n::code() {
        "en" => ',',
        "ru" => ' ',
        _ => '.',
    };
    let s = n.to_string();
    let mut out = String::from("$");
    for (i, c) in s.chars().enumerate() {
        if i > 0 && (s.len() - i) % 3 == 0 {
            out.push(sep);
        }
        out.push(c);
    }
    out
}

// ---- linhas que as páginas de antes ganham

pub(crate) fn player_rows(g: &Game<'_>, sh: &SharedRef) -> Vec<Row> {
    let cash = g.player().and_then(|me| me.cash()).ok();
    let ignored = g.player().and_then(|me| me.ignored_by_police()).unwrap_or(false);
    let guards = live_guards(g, sh);
    alloc::vec![
        Row::submenu(t("Money")).detail(cash.map(money).unwrap_or_default()).description(t("Adds cash to your wallet.")),
        Row::action(t("Body armour")).description(tf("Puts {} body armour in your inventory: put one on from there.", &[&ARMOUR])),
        Row::toggle(t("Police ignore my crimes"), ignored)
            .description(t("Crimes add no stars; stars you already have stay (clear them in Wanted level).")),
        Row::submenu(t("Bodyguards"))
            .detail(if guards > 0 { alloc::format!("{guards}/{MAX_GUARDS}") } else { String::new() })
            .description(t("Armed people who follow you, ride with you and fight for you.")),
    ]
}

pub(crate) fn vehicle_rows(g: &Game<'_>) -> Vec<Row> {
    let bulletproof = with_vehicle(g, |v| v.tyres_can_burst()).map(|b| !b).unwrap_or(false);
    alloc::vec![
        Row::toggle(t("Bulletproof tyres"), bulletproof).description(t("The tyres of the vehicle you're in don't burst.")),
        Row::action(t("Random look")).description(t("Swaps the vehicle's parts and paint for random ones the game allows.")),
        Row::action(t("Get in the nearest vehicle")).description(t("Puts you at the wheel of the closest vehicle (up to 40 m).")),
        Row::submenu(t("My garage")).detail(count_text(saved_cars(g).len())).description(t("Save vehicles with their look and spawn them again any time.")),
    ]
}

pub(crate) fn world_rows(g: &Game<'_>, w: &WorldChoices, sh: &SharedRef) -> Vec<Row> {
    let speed = g.slow_motion();
    let speed_name = SPEEDS.iter().find(|(_, s)| *s == speed).map_or_else(|| String::from(t("Slow motion")), |(n, _)| String::from(t(n)));
    alloc::vec![
        Row::submenu(t("Game speed")).detail(speed_name).description(t("Slows the whole game down, for stunts and photos.")),
        Row::submenu(t("Clock speed")).detail(t(CLOCKS[w.clock].0)).description(t("How fast the hours go by.")),
        Row::submenu(t("Rain")).detail(t(RAINS[w.rain].0)).description(t("Holds the rain at a level, whatever the weather.")),
        Row::submenu(t("Snow")).detail(t(SNOWS[w.snow].0)).description(t("Snow on the ground, whatever the weather.")),
        Row::submenu(t("Traffic")).detail(t(TRAFFICS[w.traffic].0)).description(t("Less traffic on the streets (the game can only lower it).")),
        Row::action(t("Put out fires")).description(t("Puts out every fire around you.")),
        Row::toggle(t("Free camera"), sh.borrow().cam.is_some())
            .description(t("Fly the camera around (sticks or mouse and WASD; Sprint faster, Jump up, Crouch down). Shift+F5 too.")),
    ]
}

fn count_text(n: usize) -> String {
    if n == 0 {
        String::new()
    } else {
        n.to_string()
    }
}

// ---- páginas novas

fn money_page() -> Page {
    let rows = CASH.iter().map(|&c| Row::action(alloc::format!("+ {}", money(c))).description(t("Adds cash to your wallet."))).collect();
    page(MONEY, "Money", rows)
}

/// Um passo de timer que mostra na tela o erro que der (o Z-ROX só o escreveria no zrox.log). O modelo ainda
/// carregando continua voltando como erro, para o Z-ROX chamar de novo.
fn shown(g: &Game<'_>, r: Result<()>) -> Result<()> {
    match r {
        Err(Error::ModelStreaming) => Err(Error::ModelStreaming),
        Err(e) => {
            zrox::log!("lrafa: erro: {e}");
            say(g, &error_text(&e));
            Ok(())
        }
        ok => ok,
    }
}

fn guards_page(g: &Game<'_>, sh: &SharedRef) -> Page {
    let n = live_guards(g, sh);
    page(
        GUARDS,
        "Bodyguards",
        alloc::vec![
            Row::action(t("Call a bodyguard"))
                .detail(alloc::format!("{n}/{MAX_GUARDS}"))
                .description(t("An armed bodyguard appears next to you (looks like the person nearest you).")),
            Row::action(t("Attack the nearest person")).description(t("Your bodyguards go after the person closest to you.")),
            Row::action(t("Dismiss bodyguards")).description(t("They leave and walk away.")),
        ],
    )
}

fn choice_page<T: Copy>(id: u32, title: &str, list: &[(&str, T)], chosen: usize) -> Page {
    let rows = list.iter().enumerate().map(|(i, (name, _))| Row::action(t(name)).detail(mark(i == chosen))).collect();
    page(id, title, rows)
}

fn speed_page(g: &Game<'_>) -> Page {
    let now = g.slow_motion();
    let chosen = SPEEDS.iter().position(|(_, s)| *s == now).unwrap_or(usize::MAX);
    choice_page(GAME_SPEED, "Game speed", &SPEEDS, chosen)
}

fn map_page(g: &Game<'_>) -> Page {
    let mut rows: Vec<Row> = KNOWN_PLACES
        .iter()
        .map(|&(name, group, _)| Row::action(t(name)).detail(t(group)).description(t("Marks it on your map, with the route.")))
        .collect();
    for (name, _, _) in saved_places(g) {
        rows.push(Row::action(name).detail(t("saved")).description(t("Marks it on your map, with the route.")));
    }
    page(MAP_MARK, "Mark on the map", rows)
}

// ---------------------------------------------------------------------------------------------------------------
// Garagem: nome|modelo|cor|itens instalados.

/// Um veículo salvo: nome, modelo, cor (se o jogo a deu) e os itens de visual instalados.
type SavedCar = (String, Model, Option<(u8, u8, u8)>, Vec<u32>);

fn saved_cars(g: &Game<'_>) -> Vec<SavedCar> {
    let count = g.store().get_i64("garagem").unwrap_or(0).max(0) as usize;
    let mut list = Vec::new();
    for n in 1..=count.min(MAX_GARAGE) {
        let Some(v) = g.store().get(&alloc::format!("carro.{n}")) else { continue };
        let mut it = v.rsplitn(4, '|');
        let (Some(items), Some(tint), Some(m), Some(name)) = (it.next(), it.next(), it.next(), it.next()) else { continue };
        let Ok(m) = u64::from_str_radix(m, 16) else { continue };
        let tint = u32::from_str_radix(tint, 16).ok().map(|c| ((c >> 16) as u8, (c >> 8) as u8, c as u8));
        let items = items.split(',').filter_map(|h| u32::from_str_radix(h.trim(), 16).ok()).collect();
        list.push((name.to_string(), Model::from_hash(m), tint, items));
    }
    list
}

fn store_cars(g: &Game<'_>, list: &[SavedCar]) -> Result<()> {
    let old = g.store().get_i64("garagem").unwrap_or(0).max(0) as usize;
    for (i, (name, model, tint, items)) in list.iter().enumerate() {
        let clean: String = name.chars().filter(|c| *c != '|' && *c != '\n' && *c != '\r').take(40).collect();
        let tint = tint.map_or_else(|| String::from("-"), |(r, gr, b)| alloc::format!("{:06x}", (r as u32) << 16 | (gr as u32) << 8 | b as u32));
        let items = items.iter().map(|h| alloc::format!("{h:08x}")).collect::<Vec<_>>().join(",");
        g.store().set(&alloc::format!("carro.{}", i + 1), alloc::format!("{clean}|{:016x}|{tint}|{items}", model.hash()))?;
    }
    for n in list.len() + 1..=old {
        let _ = g.store().remove(&alloc::format!("carro.{n}"));
    }
    g.store().set("garagem", list.len())
}

fn garage_page(g: &Game<'_>) -> Page {
    let mut rows = alloc::vec![
        Row::action(t("Save this vehicle")).description(t("Saves the vehicle you're in (or the one next to you): model, paint and parts.")),
        Row::submenu(t("Delete a saved vehicle")).description(t("Pick one of the saved vehicles to delete it.")),
    ];
    let list = saved_cars(g);
    if list.is_empty() {
        rows.push(Row::action(t("(no saved vehicles)")).description(t("Use Save this vehicle to add one.")));
    }
    for (name, _, _, items) in list {
        rows.push(Row::action(name).detail(tf("{} parts", &[&items.len()])).description(t("Spawns it next to you, with the saved look.")));
    }
    page(GARAGE, "My garage", rows)
}

fn garage_delete_page(g: &Game<'_>) -> Page {
    let mut rows: Vec<Row> = saved_cars(g)
        .into_iter()
        .map(|(name, _, _, _)| Row::action(name).detail(t("delete")).description(t("Select to delete this saved vehicle.")))
        .collect();
    if rows.is_empty() {
        rows.push(Row::action(t("(no saved vehicles)")));
    }
    page(GARAGE_DELETE, "Delete a saved vehicle", rows)
}

/// O nome que o jogo dá ao modelo ("Bravado Banshee"), ou o hash.
fn vehicle_name(g: &Game<'_>, model: Model) -> String {
    g.vehicle_models()
        .into_iter()
        .find(|v| v.model == model)
        .map_or_else(|| alloc::format!("{:x}", model.hash()), |v| if v.name.is_empty() { v.label() } else { v.name })
}

/// Põe no carro o visual salvo: tira os itens instalados que não estão na lista e põe os que estão. Tenta de novo
/// enquanto o carro ainda não tem visual (acabou de aparecer e o desenho dele não carregou).
fn apply_style(g: &Game<'_>, car: ScriptHandle, tint: Option<(u8, u8, u8)>, items: Vec<u32>, name: String, tries: u32) {
    g.after(STYLE_WAIT_MS, move |g| {
        let Some(v) = g.vehicle_from_handle(car) else { return Ok(()) };
        let allowed = v.custom_items().unwrap_or_default();
        if allowed.is_empty() && !items.is_empty() {
            if tries + 1 < STYLE_TRIES {
                apply_style(g, car, tint, items.clone(), name.clone(), tries + 1);
            } else {
                zrox::log!("lrafa: garagem: {name}: o carro não deu os itens de visual");
                say(g, &tf("{} spawned (without the saved look)", &[&name]));
            }
            return Ok(());
        }
        let mut changed = 0;
        for it in &allowed {
            let want = items.contains(&it.hash);
            if it.installed && !want {
                if v.remove_custom_item(it.hash).is_ok() {
                    changed += 1;
                }
            } else if !it.installed && want && v.add_custom_item(it.hash).is_ok() {
                changed += 1;
            }
        }
        if let Some((r, gr, b)) = tint {
            let _ = v.set_tint(r, gr, b);
        }
        zrox::log!("lrafa: garagem: {name}: visual posto ({changed} trocas, {} itens salvos)", items.len());
        say(g, &tf("{} spawned", &[&name]));
        Ok(())
    });
}

/// Um número pseudoaleatório (xorshift sobre o relógio do jogo; basta para sortear peças).
fn random(seed: &mut u64) -> u64 {
    let mut x = *seed | 1;
    x ^= x << 13;
    x ^= x >> 7;
    x ^= x << 17;
    *seed = x;
    x
}

// ---------------------------------------------------------------------------------------------------------------
// Guarda-costas.

fn live_guards(g: &Game<'_>, sh: &SharedRef) -> usize {
    let mut s = sh.borrow_mut();
    s.guards.retain(|&h| g.ped_from_handle(h).is_some_and(|p| p.is_alive()));
    s.guards.len()
}

/// A melhor arma para eles: um fuzil, senão uma pistola, senão a primeira que o jogo lista.
fn guard_weapon(g: &Game<'_>) -> Option<Weapon> {
    let list = g.weapons();
    let by = |word: &str| list.iter().find(|w| w.group.to_ascii_lowercase().contains(word)).map(|w| w.weapon);
    by("rifle").or_else(|| by("pistol")).or_else(|| list.first().map(|w| w.weapon))
}

fn restart_squad(g: &Game<'_>, s: &mut Shared) -> Result<()> {
    if let Some(id) = s.squad.take() {
        g.cancel(id);
    }
    if s.guards.is_empty() {
        return Ok(());
    }
    let me = g.player()?;
    let mut squad = g.squad(&me)?.formation(Formation::Wedge, GUARD_SPACING_M).gait(Gait::Run).defend(GUARD_DEFEND_M);
    for &h in &s.guards {
        if let Some(p) = g.ped_from_handle(h) {
            squad = squad.member(&p)?;
        }
    }
    s.squad = Some(squad.start());
    Ok(())
}

fn call_guard(g: &Game<'_>, sh: &SharedRef) -> Result<()> {
    if live_guards(g, sh) >= MAX_GUARDS {
        say(g, &tf("You already have {} bodyguards", &[&MAX_GUARDS]));
        return Ok(());
    }
    let me = g.player()?;
    let model = match g.peds_near(me.position()?, 60.0).first() {
        Some(p) => p.model()?,
        None => me.model()?,
    };
    // Z-ROX tenta de novo enquanto o modelo carrega (o erro ModelStreaming volta para o g.after de quem chamou).
    let guard = g.spawn_ped(model, me.ahead(2.5)?, me.heading()?)?;
    guard.set_relationship_group(RelationshipGroup::PLAYER)?;
    if let Some(w) = guard_weapon(g) {
        let _ = g.give_weapon(&guard, w, GUARD_AMMO);
    }
    let _ = guard.set_max_health(GUARD_HEALTH);
    let _ = guard.set_health(GUARD_HEALTH);
    let _ = guard.set_accuracy(GUARD_ACCURACY);
    let mut s = sh.borrow_mut();
    s.guards.push(guard.handle()?);
    restart_squad(g, &mut s)?;
    let n = s.guards.len();
    drop(s);
    zrox::log!("lrafa: guarda-costas {n} (modelo {:016x})", model.hash());
    say(g, &tf("Bodyguard {} is with you", &[&n]));
    Ok(())
}

fn dismiss_guards(g: &Game<'_>, sh: &SharedRef, delete: bool) {
    let mut s = sh.borrow_mut();
    if let Some(id) = s.squad.take() {
        g.cancel(id);
    }
    for h in s.guards.drain(..) {
        if let Some(p) = g.ped_from_handle(h) {
            if delete {
                let _ = p.entity().delete();
            } else {
                let _ = p.clear_tasks();
                let _ = p.wander();
            }
        }
    }
}

// ---------------------------------------------------------------------------------------------------------------
// Câmera livre.

fn axis(g: &Game<'_>, c: controls::Control) -> f32 {
    let v = controls::value(g, c);
    if v.abs() < CAM_DEAD {
        0.0
    } else {
        v
    }
}

/// Liga ou desliga a câmera livre. Volta se ficou ligada.
pub(crate) fn toggle_freecam(g: &Game<'_>, sh: &SharedRef) -> Result<bool> {
    if sh.borrow().cam.is_some() {
        stop_freecam(g, sh, true)?;
        return Ok(false);
    }
    if g.cameras_rendering() {
        return Err(Error::Refused("another camera is on screen"));
    }
    let me = g.player()?;
    let anchor = me.position()?;
    let view = g.gameplay_camera();
    let cam = g.create_camera(view.position, view.rotation, view.fov)?;
    g.render_cameras(&cam, 300)?;
    let shared = sh.clone();
    let mut last = g.now_ms();
    let task = g.every(CAM_TICK_MS, move |g| {
        let now = g.now_ms();
        let dt = (now.saturating_sub(last) as f32 / 1000.0).min(0.1);
        last = now;
        let mut s = shared.borrow_mut();
        let Some(fc) = s.cam.as_mut() else { return Ok(Flow::Stop) };
        if !fc.cam.exists() {
            s.cam = None;
            return Ok(Flow::Stop);
        }
        // o personagem (ou o veículo em que está) fica onde estava: os mesmos controles andariam com ele
        if let Ok(me) = g.player() {
            if me.position().is_ok_and(|p| (p - fc.anchor).length() > CAM_PIN_M) {
                match me.vehicle() {
                    Ok(Some(v)) => {
                        let _ = v.set_position(fc.anchor);
                        let _ = v.set_velocity(Vec3::new(0.0, 0.0, 0.0));
                    }
                    _ => {
                        let _ = me.set_position(fc.anchor);
                        let _ = me.set_velocity(Vec3::new(0.0, 0.0, 0.0));
                    }
                }
            }
        }
        let (turn, tilt) = (axis(g, controls::LOOK_LR), axis(g, controls::LOOK_UD));
        let (side, fwd) = (axis(g, controls::MOVE_LR), -axis(g, controls::MOVE_UD));
        let up = if controls::pressed(g, controls::JUMP) { 1.0 } else { 0.0 } - if controls::pressed(g, controls::DUCK) { 1.0 } else { 0.0 };
        if turn == 0.0 && tilt == 0.0 && side == 0.0 && fwd == 0.0 && up == 0.0 {
            return Ok(Flow::Continue);
        }
        let v = &mut fc.view;
        v.rotation.yaw -= turn * CAM_TURN * dt;
        v.rotation.pitch = (v.rotation.pitch - tilt * CAM_TURN * dt).clamp(-1.5, 1.5);
        let look = zrox::camera::direction(v.rotation);
        let flat = Vec3::new(look.x, look.y, 0.0).length().max(1e-3);
        let right = Vec3::new(look.y / flat, -look.x / flat, 0.0);
        let speed = if controls::pressed(g, controls::SPRINT) { CAM_FAST } else { CAM_SPEED };
        v.position = v.position + (look * fwd + right * side + Vec3::new(0.0, 0.0, up)) * (speed * dt);
        let view = *v;
        fc.cam.set_view(view)?;
        // o mundo carrega em volta da câmera, aonde ela for
        let _ = g.set_streaming_focus(Some(view.position), 2_000);
        Ok(Flow::Continue)
    });
    sh.borrow_mut().cam = Some(FreeCam { cam, view, task, anchor });
    zrox::log!("lrafa: camera livre ligada");
    Ok(true)
}

fn stop_freecam(g: &Game<'_>, sh: &SharedRef, blend: bool) -> Result<()> {
    let Some(fc) = sh.borrow_mut().cam.take() else { return Ok(()) };
    g.cancel(fc.task);
    let _ = g.set_streaming_focus(None, 0);
    if blend {
        g.stop_rendering_cameras(500)?;
        let cam = fc.cam;
        // a câmera só some depois de o jogo voltar para a do personagem
        g.after(600, move |_| {
            cam.destroy();
            Ok(())
        });
    } else {
        let _ = g.stop_rendering_cameras(0);
        fc.cam.destroy();
    }
    zrox::log!("lrafa: camera livre desligada");
    Ok(())
}

// ---------------------------------------------------------------------------------------------------------------
// Teleporte para o waypoint (o do menu e o do atalho Shift+F4).

/// Leva o jogador (e o veículo, se estiver num) para o waypoint. Guarda de onde saiu para o "Voltar".
pub(crate) fn teleport_waypoint(g: &Game<'_>, sh: &SharedRef) -> Result<()> {
    let Some((x, y)) = g.waypoint() else {
        say(g, t("Mark a waypoint on the map first"));
        return Ok(());
    };
    let me = g.player()?;
    let from = (me.position()?, me.heading()?);
    // Dentro de um veículo o jogo recusava ("get out of the vehicle first": o segundo erro mais comum do menu no
    // painel): o veículo vai junto, pousado no chão do marcador pela altura do terreno.
    if let Some(v) = me.vehicle()? {
        let Some(h) = g.terrain_height(x, y) else {
            say(g, t("The ground at the waypoint hasn't loaded yet: get out of the vehicle to go there"));
            return Ok(());
        };
        v.set_position(Vec3::new(x, y, h + 2.0))?;
        let _ = v.set_velocity(Vec3::new(0.0, 0.0, 0.0));
    } else {
        me.teleport_to_waypoint()?;
    }
    sh.borrow_mut().back = Some(from);
    say(g, t("Teleporting to the waypoint"));
    Ok(())
}

// ---------------------------------------------------------------------------------------------------------------
// O que o menu faz com as linhas e páginas novas. Volta `true` se o evento era de uma delas.

impl LRafaMenu {
    /// Troca as linhas da página aberta pelas de `p` (a mesma página, atualizada).
    fn refresh(menu: &mut Menu, p: Page) {
        if let Some(cur) = menu.page_mut() {
            *cur = p;
        }
    }

    pub(crate) fn extra(&mut self, g: &Game<'_>, menu: &mut Menu, event: &Event) -> Result<bool> {
        let sh = self.shared.clone();
        match *event {
            // ---- jogador
            Event::Selected { page: PLAYER, row: PLAYER_MONEY } => menu.push(money_page()),
            Event::Selected { page: MONEY, row } => {
                let Some(&amount) = CASH.get(row) else { return Ok(true) };
                g.player()?.give_cash(amount)?;
                zrox::log!("lrafa: dinheiro +{amount}");
                // o jogo põe o dinheiro um pouco depois: o saldo novo aparece em seguida
                g.after(800, move |g| {
                    let now = g.player()?.cash()?;
                    say(g, &tf("{} added (you have {})", &[&money(amount), &money(now)]));
                    Ok(())
                });
            }
            Event::Selected { page: PLAYER, row: PLAYER_ARMOUR } => {
                g.player()?.give_armour(ARMOUR)?;
                say(g, &tf("{} body armour in your inventory", &[&ARMOUR]));
            }
            Event::Toggled { page: PLAYER, row: PLAYER_POLICE, on } => {
                g.player()?.set_ignored_by_police(on)?;
                say(g, &alloc::format!("{}: {}", t("Police ignore my crimes"), on_off(on)));
            }
            Event::Selected { page: PLAYER, row: PLAYER_GUARDS } => menu.push(guards_page(g, &sh)),
            Event::Selected { page: GUARDS, row: 0 } => {
                let shared = sh.clone();
                // um passo de timer: se o modelo tiver de carregar, roda de novo até carregar
                g.after(0, move |g| {
                    let r = call_guard(g, &shared);
                    shown(g, r)
                });
            }
            Event::Selected { page: GUARDS, row: 1 } => {
                if live_guards(g, &sh) == 0 {
                    say(g, t("You have no bodyguards"));
                    return Ok(true);
                }
                let me = g.player()?;
                let s = sh.borrow();
                let target = g
                    .peds_near(me.position()?, 50.0)
                    .into_iter()
                    .find(|p| p.handle().is_ok_and(|h| !s.guards.contains(&h)))
                    .ok_or(Error::NotFound)?;
                for &h in &s.guards {
                    if let Some(p) = g.ped_from_handle(h) {
                        let _ = p.fight(&target);
                    }
                }
                say(g, t("Bodyguards attacking"));
            }
            Event::Selected { page: GUARDS, row: 2 } => {
                if live_guards(g, &sh) == 0 {
                    say(g, t("You have no bodyguards"));
                    return Ok(true);
                }
                dismiss_guards(g, &sh, false);
                say(g, t("Bodyguards dismissed"));
                Self::refresh(menu, guards_page(g, &sh));
            }

            // ---- veículo
            Event::Toggled { page: VEHICLE, row: VEHICLE_TYRES, on } => {
                with_vehicle(g, |v| v.set_tyres_can_burst(!on))?;
                say(g, &alloc::format!("{}: {}", t("Bulletproof tyres"), on_off(on)));
            }
            Event::Selected { page: VEHICLE, row: VEHICLE_LOOK } => {
                let changed = with_vehicle(g, |v| {
                    let items = v.custom_items()?;
                    if items.is_empty() {
                        return Err(Error::Refused("this vehicle has no parts to change"));
                    }
                    let mut seed = g.now_ms() ^ 0x9E37_79B9_7F4A_7C15;
                    // um item por tipo (os do mesmo tipo são alternativas: uma cor, uma roda, um para-choque...)
                    let mut slots: Vec<u32> = items.iter().map(|i| i.slot).collect();
                    slots.sort_unstable();
                    slots.dedup();
                    let mut changed = 0;
                    for slot in slots {
                        let group: Vec<_> = items.iter().filter(|i| i.slot == slot).collect();
                        if group.len() < 2 {
                            continue;
                        }
                        let pick = group[(random(&mut seed) % group.len() as u64) as usize];
                        if pick.installed {
                            continue;
                        }
                        for i in group.iter().filter(|i| i.installed) {
                            let _ = v.remove_custom_item(i.hash);
                        }
                        if v.add_custom_item(pick.hash).is_ok() {
                            changed += 1;
                        }
                    }
                    let c = random(&mut seed);
                    let _ = v.set_tint(c as u8, (c >> 8) as u8, (c >> 16) as u8);
                    Ok(changed)
                })?;
                zrox::log!("lrafa: visual aleatório ({changed} trocas)");
                say(g, &tf("New look ({} parts changed)", &[&changed]));
            }
            Event::Selected { page: VEHICLE, row: VEHICLE_ENTER } => {
                let me = g.player()?;
                if me.vehicle()?.is_some() {
                    say(g, t("You're already in a vehicle"));
                    return Ok(true);
                }
                let v = g.closest_vehicle(ENTER_RADIUS_M).map_err(|_| Error::Refused("no vehicle within 40 m"))?;
                // moto ou bicicleta: monta pela animação do jogo (sentar direto deixava o personagem preso em pé)
                if v.wheel_count().unwrap_or(4) <= 2 {
                    let _ = me.clear_tasks();
                    me.enter_vehicle(&v, zrox::Seat::Driver, zrox::Gait::Run, Some(8000))?;
                } else {
                    me.enter(&v)?;
                }
                say(g, t("In the nearest vehicle"));
            }
            Event::Selected { page: VEHICLE, row: VEHICLE_GARAGE } => menu.push(garage_page(g)),
            Event::Selected { page: GARAGE, row: GARAGE_SAVE } => {
                let list = saved_cars(g);
                if list.len() >= MAX_GARAGE {
                    say(g, &tf("You already have {} saved vehicles: delete one first", &[&MAX_GARAGE]));
                    return Ok(true);
                }
                let (model, tint, items) = with_vehicle(g, |v| {
                    let installed: Vec<u32> = v.custom_items().unwrap_or_default().into_iter().filter(|i| i.installed).map(|i| i.hash).collect();
                    Ok((v.model()?, v.tint().ok(), installed))
                })?;
                let suggestion = vehicle_name(g, model);
                let initial = suggestion.clone();
                menu.close();
                g.ask_text(&i18n::title("Name of the vehicle"), &initial, move |g, name| {
                    let Some(name) = name else {
                        say(g, t("Vehicle not saved"));
                        return Ok(());
                    };
                    let name = if name.trim().is_empty() { suggestion } else { String::from(name.trim()) };
                    let mut list = saved_cars(g);
                    zrox::log!("lrafa: garagem: salvo {:016x} com {} itens", model.hash(), items.len());
                    list.push((name.clone(), model, tint, items));
                    store_cars(g, &list)?;
                    say(g, &tf("Saved: {} (F4 > Vehicle > My garage)", &[&name]));
                    Ok(())
                })?;
            }
            Event::Selected { page: GARAGE, row: GARAGE_DEL } => menu.push(garage_delete_page(g)),
            Event::Selected { page: GARAGE, row } if row >= GARAGE_FIRST => {
                let Some((name, model, tint, items)) = saved_cars(g).get(row - GARAGE_FIRST).cloned() else { return Ok(true) };
                remember_vehicle(g, model);
                g.after(0, move |g| {
                    let r = spawn(g, model).map(|car| {
                        if let Some(car) = car {
                            apply_style(g, car, tint, items.clone(), name.clone(), 0);
                        }
                    });
                    shown(g, r)
                });
            }
            Event::Selected { page: GARAGE_DELETE, row } => {
                let mut list = saved_cars(g);
                if row < list.len() {
                    let (name, _, _, _) = list.remove(row);
                    store_cars(g, &list)?;
                    say(g, &tf("Deleted: {}", &[&name]));
                    Self::refresh(menu, garage_delete_page(g));
                }
            }

            // ---- mundo
            Event::Selected { page: WORLD, row: WORLD_SPEED } => menu.push(speed_page(g)),
            Event::Selected { page: GAME_SPEED, row } => {
                let Some(&(name, scale)) = SPEEDS.get(row) else { return Ok(true) };
                g.set_slow_motion(scale)?;
                say(g, &tf("Game speed: {}", &[&t(name)]));
                Self::refresh(menu, speed_page(g));
            }
            Event::Selected { page: WORLD, row: WORLD_CLOCK } => menu.push(choice_page(CLOCK_SPEED, "Clock speed", &CLOCKS, self.world.clock)),
            Event::Selected { page: CLOCK_SPEED, row } => {
                let Some(&(name, ms)) = CLOCKS.get(row) else { return Ok(true) };
                if row == 0 {
                    g.reset_minute_length();
                } else {
                    g.set_minute_length(ms)?;
                }
                self.world.clock = row;
                say(g, &tf("Clock speed: {}", &[&t(name)]));
                Self::refresh(menu, choice_page(CLOCK_SPEED, "Clock speed", &CLOCKS, row));
            }
            Event::Selected { page: WORLD, row: WORLD_RAIN } => menu.push(choice_page(RAIN, "Rain", &RAINS, self.world.rain)),
            Event::Selected { page: RAIN, row } => {
                let Some(&(name, level)) = RAINS.get(row) else { return Ok(true) };
                g.set_rain_level(level)?;
                self.world.rain = row;
                say(g, &tf("Rain: {}", &[&t(name)]));
                Self::refresh(menu, choice_page(RAIN, "Rain", &RAINS, row));
            }
            Event::Selected { page: WORLD, row: WORLD_SNOW } => menu.push(choice_page(SNOW, "Snow", &SNOWS, self.world.snow)),
            Event::Selected { page: SNOW, row } => {
                let Some(&(name, level)) = SNOWS.get(row) else { return Ok(true) };
                g.set_snow_level(level)?;
                self.world.snow = row;
                say(g, &tf("Snow: {}", &[&t(name)]));
                Self::refresh(menu, choice_page(SNOW, "Snow", &SNOWS, row));
            }
            Event::Selected { page: WORLD, row: WORLD_TRAFFIC } => {
                menu.push(choice_page(TRAFFIC, "Traffic", &TRAFFICS, self.world.traffic))
            }
            Event::Selected { page: TRAFFIC, row } => {
                let Some(&(name, density)) = TRAFFICS.get(row) else { return Ok(true) };
                if self.no_npcs {
                    say(g, t("Turn off No NPCs first"));
                    return Ok(true);
                }
                g.set_traffic_density(density)?;
                g.set_parked_vehicle_density(density)?;
                self.world.traffic = row;
                say(g, &tf("Traffic: {}", &[&t(name)]));
                Self::refresh(menu, choice_page(TRAFFIC, "Traffic", &TRAFFICS, row));
            }
            Event::Selected { page: WORLD, row: WORLD_FIRES } => {
                let pos = g.player()?.position()?;
                let n = g.extinguish_fires_in_range(pos, FIRES_RADIUS_M)?;
                say(g, &if n == 0 { String::from(t("No fires around you")) } else { tf("{} fires put out", &[&n]) });
            }
            Event::Toggled { page: WORLD, row: WORLD_FREECAM, .. } => {
                let on = toggle_freecam(g, &sh)?;
                if on {
                    // com o menu aberto, as setas e o controle iriam para ele
                    menu.close();
                    say(g, t("Free camera on: sticks or mouse and WASD move it; Shift+F5 or F4 > World turns it off"));
                } else {
                    say(g, &alloc::format!("{}: {}", t("Free camera"), on_off(false)));
                }
            }

            // ---- teleporte
            Event::Selected { page: TELEPORT, row: TP_MARK } => menu.push(map_page(g)),
            Event::Selected { page: MAP_MARK, row } => {
                let (name, to) = if let Some(&(name, _, [x, y, z])) = KNOWN_PLACES.get(row) {
                    (String::from(t(name)), Vec3::new(x, y, z))
                } else {
                    let Some((name, pos, _)) = saved_places(g).get(row - KNOWN_PLACES.len()).cloned() else { return Ok(true) };
                    (name, pos)
                };
                g.set_waypoint(to)?;
                say(g, &tf("Marked on the map: {}", &[&name]));
            }
            _ => return Ok(false),
        }
        Ok(true)
    }
}

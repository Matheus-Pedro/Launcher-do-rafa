//! O idioma do LRafa Menu: português, inglês, espanhol ou russo.
//!
//! O código escreve as frases em inglês (`t("Heal")`); a tabela (`i18n_table.rs`, gerada por `traducoes.py`)
//! dá o português, o espanhol e o russo. O idioma vem do Launcher do Rafa (`idioma` em `[mod]` no zrox.toml do
//! port, gravado pelo launcher a cada jogo); o escolhido dentro do jogo (Configurações > Idioma, guardado no
//! store.txt do mod) vale por cima, até a pessoa escolher "Automático" de novo.

use alloc::string::String;
use core::fmt::Write;
use core::sync::atomic::{AtomicU8, Ordering};

include!("i18n_table.rs");

const PT: u8 = 0;
const EN: u8 = 1;
const ES: u8 = 2;
const RU: u8 = 3;
const NONE: u8 = 255;

const CODES: [&str; 4] = ["pt", "en", "es", "ru"];
const NAMES: [&str; 4] = ["Português", "English", "Español", "Русский"];

/// O idioma do launcher.
static LAUNCHER: AtomicU8 = AtomicU8::new(PT);
/// O escolhido no jogo (NONE = segue o launcher).
static CHOSEN: AtomicU8 = AtomicU8::new(NONE);

/// "pt", "pt-BR", "EN", "es_ES", "ru"... -> o idioma (None se não for um dos quatro).
fn parse(code: &str) -> Option<u8> {
    let c = code.trim().trim_matches('"');
    let two = c.get(0..2)?;
    CODES.iter().position(|x| x.eq_ignore_ascii_case(two)).map(|i| i as u8)
}

/// Guarda o idioma do launcher (um código que não for um dos quatro fica em português).
pub fn set_launcher(code: &str) {
    LAUNCHER.store(parse(code).unwrap_or(PT), Ordering::Relaxed);
}

/// O idioma escolhido no jogo (None = volta a seguir o launcher).
pub fn apply_override(code: Option<&str>) {
    CHOSEN.store(code.and_then(parse).unwrap_or(NONE), Ordering::Relaxed);
}

fn current() -> u8 {
    match CHOSEN.load(Ordering::Relaxed) {
        NONE => LAUNCHER.load(Ordering::Relaxed),
        c => c,
    }
}

/// Se o idioma segue o launcher.
pub fn is_auto() -> bool {
    CHOSEN.load(Ordering::Relaxed) == NONE
}

/// O código do idioma em uso ("pt", "en", "es", "ru").
pub fn code() -> &'static str {
    CODES[current() as usize]
}

/// O código do idioma do launcher.
pub fn launcher_code() -> &'static str {
    CODES[LAUNCHER.load(Ordering::Relaxed) as usize]
}

/// O nome do idioma em uso, nele mesmo ("Português").
pub fn name() -> &'static str {
    NAMES[current() as usize]
}

/// O nome do idioma do launcher.
pub fn launcher_name() -> &'static str {
    NAMES[LAUNCHER.load(Ordering::Relaxed) as usize]
}

/// A frase `en` no idioma do menu (a própria frase, se não estiver na tabela).
pub fn t(en: &str) -> &str {
    let lang = current();
    if lang == EN {
        return EN_SDK.iter().find(|(k, _)| *k == en).map_or(en, |(_, v)| *v);
    }
    match TABLE.binary_search_by(|(k, ..)| k.as_bytes().cmp(en.as_bytes())) {
        Ok(i) => {
            let (_, pt, es, ru) = TABLE[i];
            match lang {
                PT => pt,
                ES => es,
                RU => ru,
                _ => en,
            }
        }
        Err(_) => en,
    }
}

/// Se a frase está na tabela (as mensagens do SDK sem tradução aparecem como "O jogo recusou: ...").
pub fn known(en: &str) -> bool {
    TABLE.binary_search_by(|(k, ..)| k.as_bytes().cmp(en.as_bytes())).is_ok()
}

/// A frase `en` traduzida, com cada `{}` trocado pelo próximo de `args`.
pub fn tf(en: &str, args: &[&dyn core::fmt::Display]) -> String {
    let pattern = t(en);
    let mut out = String::with_capacity(pattern.len() + 16);
    let mut args = args.iter();
    let mut rest = pattern;
    while let Some(i) = rest.find("{}") {
        out.push_str(&rest[..i]);
        if let Some(a) = args.next() {
            let _ = write!(out, "{a}");
        }
        rest = &rest[i + 2..];
    }
    out.push_str(rest);
    out
}

/// O título de uma página, traduzido, com a marca do idioma na frente para o visual do LRafa Menu
/// (menu/Menu.hx tira a marca e traduz os textos fixos dele: MENU PRINCIPAL, BUSCA, LIGADO...).
pub fn title(en: &str) -> String {
    let mut s = String::from("\u{1}");
    s.push_str(code());
    s.push('\u{1}');
    s.push_str(t(en));
    s
}

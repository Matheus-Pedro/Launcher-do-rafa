//! Testes das traduções do LRafa Menu (o i18n.rs do mod, compilado no PC):
//! cargo test --target x86_64-unknown-linux-gnu (ou o alvo do seu PC).
#![no_std]
extern crate alloc;

#[path = "../../src/i18n.rs"]
pub mod i18n;

#[cfg(test)]
mod tests {
    use super::i18n::*;

    #[test]
    fn tabela_em_ordem_para_a_busca_binaria() {
        for w in TABLE.windows(2) {
            assert!(w[0].0.as_bytes() < w[1].0.as_bytes(), "{} / {}", w[0].0, w[1].0);
        }
        for (k, ..) in TABLE {
            assert!(known(k), "{k}");
        }
    }

    // Um teste só: o idioma é global (estático), testes em paralelo se atrapalhariam.
    #[test]
    fn idiomas() {
        set_launcher("pt-BR");
        apply_override(None);
        assert_eq!(code(), "pt");
        assert!(is_auto());
        assert_eq!(t("Heal"), "Curar");
        assert_eq!(t("frase que não está na tabela"), "frase que não está na tabela");
        assert_eq!(tf("Cleared {} vehicles and {} people", &[&3, &4]), "Tirados 3 veículos e 4 pessoas");
        assert_eq!(title("Player"), "\u{1}pt\u{1}Jogador");

        // escolhido no jogo vale por cima do launcher
        apply_override(Some("ru"));
        assert_eq!(code(), "ru");
        assert!(!is_auto());
        assert_eq!(t("God mode"), "Режим бога");
        assert_eq!(tf("{} stars", &[&5]), "Звёзд: 5");
        assert_eq!(title("Player"), "\u{1}ru\u{1}Игрок");

        apply_override(Some("EN"));
        assert_eq!(t("God mode"), "God mode");
        assert_eq!(t("vehicle creation"), "the game wouldn't create the vehicle right now");

        // "Automático": volta ao do launcher
        apply_override(None);
        set_launcher("es");
        assert_eq!(t("Weapons"), "Armas");
        assert_eq!(name(), "Español");
        assert_eq!(launcher_name(), "Español");

        // códigos estranhos não quebram nada
        set_launcher("xx");
        assert_eq!(code(), "pt");
        set_launcher("\"ru\"");
        assert_eq!(code(), "ru");
        set_launcher("");
        assert_eq!(code(), "pt");
        apply_override(Some("??"));
        assert!(is_auto());

        // um {} a mais ou a menos nos argumentos não derruba
        assert_eq!(tf("Place {}", &[]), "Lugar ");
        assert_eq!(tf("Heal", &[&1]), "Curar");
    }
}

//! Z-ROX no Launcher do Rafa (zrox_rafa.dll).
//!
//! O `Z-ROX.exe` original liga o trainer no jogo de FORA: abre os processos do PC com acesso total procurando o jogo,
//! reserva memória executável nele, pausa as threads e reescreve o código. Funciona, mas é exatamente o que um vírus
//! faz, e o Windows acusa cavalo de troia.
//!
//! Aqui a mesma ligação acontece de DENTRO do port: o Carregador do Rafa (d3dcompiler_47.dll, que o port já carrega)
//! chama `victory_on_title_mapped` no momento em que o port acabou de mapear o jogo, antes de o código do jogo rodar.
//! Esta DLL então:
//!   1. confere que é a versão do jogo que o Z-ROX conhece (data e tamanho da imagem);
//!   2. liga o trainer como o zrox-patch faz (lendo o game_scarlett_master.exe, só leitura);
//!   3. põe a seção do trainer logo depois da imagem do jogo, no próprio processo;
//!   4. escreve o desvio no código do jogo, com as outras threads do port pausadas (nenhuma dentro dos bytes trocados).
//! Nenhum outro programa é aberto, nada é escrito no disco além do log (<pasta do jogo>\zrox\zrox_rafa.log).
//!
//! Qualquer problema vira uma linha no log e o jogo segue sem o menu: nunca derruba o jogo.

use std::ffi::c_void;
use std::fmt::Write as _;
use std::io::Write as _;
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use std::time::{Duration, Instant};

use windows_sys::Win32::Foundation::{CloseHandle, HANDLE, INVALID_HANDLE_VALUE};
use windows_sys::Win32::System::Diagnostics::Debug::{FlushInstructionCache, GetThreadContext, CONTEXT, CONTEXT_CONTROL_AMD64};
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Thread32First, Thread32Next, TH32CS_SNAPTHREAD, THREADENTRY32,
};
use windows_sys::Win32::System::Memory::{
    VirtualAlloc, VirtualProtect, VirtualQuery, MEMORY_BASIC_INFORMATION, MEM_COMMIT, MEM_FREE, MEM_RESERVE,
    PAGE_EXECUTE_READWRITE,
};
use windows_sys::Win32::System::Threading::{
    GetCurrentProcess, GetCurrentProcessId, GetCurrentThreadId, OpenThread, ResumeThread, SuspendThread,
    THREAD_GET_CONTEXT, THREAD_QUERY_INFORMATION, THREAD_SUSPEND_RESUME,
};
use zrox_layout::game::SUPPORTED;
use zrox_patch::pe::Pe;

const SECTION: &str = ".zrox";
/// Os blocos em que o Windows reserva memória (64 KiB).
const GRAIN: usize = 0x1_0000;
/// O começo do erro de uma reserva recusada (o launcher e o painel leem este texto).
const RESERVE_FAILED: &str = "não deu para reservar a memória";

/// O nome no log e o arquivo do log: com a feature `lrafa` esta DLL leva o LDR Menu (lrafa_menu.dll) em vez do
/// trainer do Z-ROX (zrox_rafa.dll); o resto é igual.
#[cfg(not(feature = "lrafa"))]
const NAME: &str = "Z-ROX";
#[cfg(not(feature = "lrafa"))]
const LOG_FILE: &str = "zrox_rafa.log";
#[cfg(feature = "lrafa")]
const NAME: &str = "LRafa Menu";
#[cfg(feature = "lrafa")]
const LOG_FILE: &str = "lrafa_menu.log";
/// O nome do mod para o Z-ROX (a pasta mods\<nome>\ do store.txt dele, com os lugares salvos e o idioma).
#[cfg(not(feature = "lrafa"))]
const MOD_NAME: &str = "zrox-trainer";
#[cfg(feature = "lrafa")]
const MOD_NAME: &str = "lrafa-menu";

/// O que o Carregador do Rafa passa (o mesmo do ScriptHook VI).
#[repr(C)]
pub struct TitleInfo {
    pub struct_size: u32,
    pub version: u32,
    pub image_base: *mut c_void,
    pub image_size: u64,
    pub exe_path: *const u16,
}

// ------------------------------------------------------------------ log

static LOG: Mutex<Option<PathBuf>> = Mutex::new(None);

fn log(msg: &str) {
    let Ok(guard) = LOG.lock() else { return };
    let Some(path) = guard.as_ref() else { return };
    if let Ok(mut f) = std::fs::OpenOptions::new().create(true).append(true).open(path) {
        let t = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        let _ = writeln!(f, "[{t}] {msg}");
    }
}

fn wide_to_path(p: *const u16) -> Option<PathBuf> {
    if p.is_null() {
        return None;
    }
    let mut len = 0usize;
    // SAFETY: o carregador passa uma string terminada em zero.
    unsafe {
        while *p.add(len) != 0 && len < 32768 {
            len += 1;
        }
        Some(PathBuf::from(String::from_utf16_lossy(std::slice::from_raw_parts(p, len))))
    }
}

// ------------------------------------------------------------------ a entrada

/// Chamada pelo Carregador do Rafa logo depois de o port mapear o jogo. 0 = Z-ROX ligado; outro = não ligou (o jogo
/// segue sem o menu; o motivo está no log).
///
/// # Safety
/// `info` aponta para um TitleInfo válido durante a chamada.
#[no_mangle]
pub unsafe extern "C" fn victory_on_title_mapped(info: *const TitleInfo) -> i32 {
    let result = std::panic::catch_unwind(|| unsafe { start(info) });
    match result {
        Ok(Ok(())) => 0,
        Ok(Err(e)) => {
            log(&format!("{NAME} NÃO ligou: {e}"));
            1
        }
        Err(_) => {
            log(&format!("{NAME} NÃO ligou: erro inesperado (o jogo segue sem o menu)"));
            2
        }
    }
}

unsafe fn start(info: *const TitleInfo) -> Result<(), String> {
    let info = info.as_ref().ok_or("sem TitleInfo")?;
    if (info.struct_size as usize) < std::mem::size_of::<TitleInfo>() {
        return Err("TitleInfo de outra versão do carregador".into());
    }
    let game = wide_to_path(info.exe_path).ok_or("sem o caminho do jogo")?;
    let dir = game.parent().map(Path::to_path_buf).unwrap_or_default().join("zrox");
    let _ = std::fs::create_dir_all(&dir);
    if let Ok(mut g) = LOG.lock() {
        *g = Some(dir.join(LOG_FILE));
    }
    log(&format!("---- {NAME} (Launcher do Rafa) {}: jogo em {:p}", env!("CARGO_PKG_VERSION"), info.image_base));
    // A pasta onde o mod guarda as coisas dele (store.txt: os lugares salvos e o idioma do LDR Menu, as roupas do
    // Z-ROX): mods\<mod> ao lado do .exe do port. O runtime do Z-ROX cria uma pasta de cada vez e falhava sem a mods
    // ("can't create the mod's folder"); daqui, com o std, ela já fica pronta antes de o jogo rodar.
    if let Some(port_dir) = std::env::current_exe().ok().as_deref().and_then(Path::parent) {
        let store = port_dir.join("mods").join(MOD_NAME);
        if let Err(e) = std::fs::create_dir_all(&store) {
            log(&format!("não deu para criar a pasta do mod ({e}): o que ele guarda não vai ficar salvo"));
        }
        // Até 03/12/2026 o mod perguntava a pasta ao jogo e guardava o store.txt (lugares salvos, idioma escolhido,
        // roupas) em <pasta do jogo>\mods\<mod>; agora é ao lado do .exe do port. O que já estava salvo vem junto,
        // uma vez (só se aqui ainda não tem nenhum).
        if let Some(old) = game.parent().map(|g| g.join("mods").join(MOD_NAME).join("store.txt")) {
            let new = store.join("store.txt");
            if old != new && old.is_file() && !new.exists() {
                match std::fs::copy(&old, &new) {
                    Ok(_) => log("o store.txt de antes (na pasta do jogo) veio para a pasta do port"),
                    Err(e) => log(&format!("não deu para trazer o store.txt de antes ({e})")),
                }
            }
        }
    }

    let base = info.image_base as usize;
    let (stamp, size) = image_header(base).ok_or("a imagem do jogo não tem um cabeçalho PE")?;
    if stamp != SUPPORTED.timestamp || size != SUPPORTED.size_of_image {
        return Err(format!(
            "versão do jogo diferente da que o Z-ROX conhece (data {stamp:08X}, {size} bytes; o Z-ROX é para {:08X}, {} bytes)",
            SUPPORTED.timestamp, SUPPORTED.size_of_image
        ));
    }
    let t = Instant::now();
    let first = link(&game, None)?;
    // O lugar da seção: o primeiro trecho livre depois do jogo. Se o Windows recusar a reserva ali (outra thread do
    // port pegou o trecho entre a consulta e a reserva: "não deu para reservar a memória", visto no painel), tenta o
    // trecho livre seguinte, até 4 vezes, em vez de desistir do menu na primeira.
    let mut from = (base + first.section_rva as usize).next_multiple_of(GRAIN);
    let mut first = Some(first);
    let mut tries = 0;
    loop {
        tries += 1;
        let size = first.as_ref().map_or(0, |l| l.section.len());
        let at = place(base, from, size)?;
        let rva = (at - base) as u32;
        let linked = match first.take() {
            Some(l) if rva == l.section_rva => l,
            _ => link(&game, Some(rva))?,
        };
        match inject(base, &linked) {
            Ok(()) => break,
            Err(e) if tries < 4 && e.starts_with(RESERVE_FAILED) => {
                log(&format!("{e}: tentando o trecho livre seguinte"));
                from = at + GRAIN;
                first = Some(linked);
            }
            Err(e) => return Err(e),
        }
    }
    log(&format!("{NAME} ligado em {:.1} s: F4 (ou RB + seta para a esquerda) abre o menu", t.elapsed().as_secs_f32()));
    Ok(())
}

fn image_header(base: usize) -> Option<(u32, u32)> {
    // SAFETY: a imagem acabou de ser mapeada pelo Windows; o cabeçalho cabe na primeira página.
    let h = unsafe { std::slice::from_raw_parts(base as *const u8, 0x400) };
    let nt = u32_at(h, 0x3C) as usize;
    (h.starts_with(b"MZ") && h.get(nt..nt + 4) == Some(b"PE\0\0".as_slice())).then(|| (u32_at(h, nt + 8), u32_at(h, nt + 24 + 56)))
}

fn u32_at(b: &[u8], o: usize) -> u32 {
    b.get(o..o + 4).map_or(0, |s| u32::from_le_bytes(s.try_into().unwrap()))
}

// ------------------------------------------------------------------ ligar (como o zrox-inject, sem outro processo)

/// O que vai para a memória: a seção ligada (para a base preferida do jogo) e o desvio.
struct Link {
    image_base: u64,
    size_of_image: u32,
    section_rva: u32,
    section: Vec<u8>,
    relocs: Vec<u32>,
    hook_site: u32,
    hook_old: Vec<u8>,
    hook_new: Vec<u8>,
}

/// Liga o trainer embutido (com as configurações dele) como o zrox-patch faria, e tira o que vai para a memória.
fn link(game: &Path, section_rva: Option<u32>) -> Result<Link, String> {
    let dll = zrox_patch::easy::default_mod().ok_or(format!("esta DLL do {NAME} foi compilada sem o mod"))?;
    let config = zrox_patch::config_text(&zrox_patch::easy::default_config()?).map_err(|e| e.0)?;
    let inputs = [zrox_patch::ModInput { name: MOD_NAME.into(), dll, config }];
    let exe = std::fs::read(game).map_err(|e| format!("não deu para ler {}: {e}", game.display()))?;
    let (out, report) = zrox_patch::patch_mods_at(&exe, &inputs, &SUPPORTED, section_rva).map_err(|e| e.0)?;
    let pe = Pe::parse(&exe).map_err(|e| e.0)?;
    let out_pe = Pe::parse(&out).map_err(|e| e.0)?;
    let sec = out_pe.sections.iter().find(|s| s.name() == SECTION).ok_or("o resultado não tem a seção .zrox")?;
    let raw = out
        .get(sec.raw_offset as usize..(sec.raw_offset + sec.raw_size) as usize)
        .ok_or("a seção .zrox passa do fim do arquivo")?;
    let mut section = raw.to_vec();
    section.resize(sec.virtual_size.max(sec.raw_size) as usize, 0);
    let hook_len = report.trampoline.map_or(5, |t| (t.relocated as usize).max(5));
    let hook_old = pe.bytes(&exe, report.hook_site, hook_len).map_err(|e| e.0)?.to_vec();
    let hook_new = out_pe.bytes(&out, report.hook_site, hook_len).map_err(|e| e.0)?.to_vec();
    log(&format!("trainer ligado: {} mod(s), {} bytes, desvio em {:#x}", report.mods.len(), section.len(), report.hook_site));
    Ok(Link {
        image_base: pe.image_base,
        size_of_image: pe.size_of_image,
        section_rva: sec.virtual_address,
        section,
        relocs: report.new_relocs,
        hook_site: report.hook_site,
        hook_old,
        hook_new,
    })
}

fn query(at: usize) -> Option<MEMORY_BASIC_INFORMATION> {
    // SAFETY: só uma struct de saída.
    let mut m: MEMORY_BASIC_INFORMATION = unsafe { std::mem::zeroed() };
    let n = unsafe { VirtualQuery(at as *const c_void, &mut m, std::mem::size_of::<MEMORY_BASIC_INFORMATION>()) };
    (n != 0).then_some(m)
}

/// O primeiro trecho livre (em blocos de 64 KiB) depois da imagem do jogo que cabe a seção, perto o bastante para os
/// saltos de 32 bits do jogo alcançarem.
fn place(base: usize, from: usize, size: usize) -> Result<usize, String> {
    let mut at = from.next_multiple_of(GRAIN);
    // Até onde os saltos de 32 bits alcançam nos dois sentidos (do jogo para a seção e de volta): 2 GiB menos uma
    // folga. Era 1,5 GiB, e em alguns PCs não sobrava um trecho livre nesse espaço ("sem memória livre perto do jogo").
    let limit = base + 0x7C00_0000;
    while at + size < limit {
        let Some(m) = query(at) else { break };
        let end = m.BaseAddress as usize + m.RegionSize;
        if m.State == MEM_FREE && end >= at + size {
            return Ok(at);
        }
        at = end.next_multiple_of(GRAIN);
    }
    Err("sem memória livre perto do jogo para o trainer; nada foi mudado".into())
}

fn inject(base: usize, link: &Link) -> Result<(), String> {
    let site = base + link.hook_site as usize;
    // SAFETY: o código do jogo, dentro da imagem mapeada.
    let now = unsafe { std::slice::from_raw_parts(site as *const u8, link.hook_new.len()) }.to_vec();
    if now != link.hook_old {
        let mut hex = String::new();
        for b in &now {
            let _ = write!(hex, "{b:02X} ");
        }
        return Err(format!("o código do jogo no ponto do desvio não é o esperado ({hex}); nada foi mudado"));
    }
    let at = base + link.section_rva as usize;
    // as referências da seção, da base preferida do jogo para onde ele está
    let mut section = link.section.clone();
    let delta = (base as u64).wrapping_sub(link.image_base);
    for &r in &link.relocs {
        let o = (r - link.section_rva) as usize;
        let v = u64::from_le_bytes(section[o..o + 8].try_into().unwrap());
        section[o..o + 8].copy_from_slice(&v.wrapping_add(delta).to_le_bytes());
    }
    // SAFETY: um trecho novo, exatamente em `at`, neste processo.
    let got = unsafe { VirtualAlloc(at as *const c_void, section.len(), MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE) };
    if got as usize != at {
        return Err(format!("{RESERVE_FAILED} em {at:#x}; nada foi mudado"));
    }
    // SAFETY: a memória que acabamos de reservar, do tamanho da seção.
    unsafe { std::ptr::copy_nonoverlapping(section.as_ptr(), at as *mut u8, section.len()) };
    log(&format!("trainer posto em {at:#x} ({} bytes, {} referências ajustadas)", section.len(), link.relocs.len()));
    let _ = link.size_of_image;
    hook(site, &link.hook_new)
}

/// Escreve o desvio com as outras threads do port pausadas, nenhuma dentro dos bytes trocados.
fn hook(site: usize, bytes: &[u8]) -> Result<(), String> {
    let len = bytes.len();
    let until = Instant::now() + Duration::from_secs(10);
    loop {
        let threads = suspend_others();
        let inside = threads.iter().any(|&t| rip(t).is_some_and(|r| r > site && r < site + len));
        if !inside {
            let mut old = 0u32;
            // SAFETY: a página do código do jogo; a proteção volta depois.
            let ok = unsafe { VirtualProtect(site as *const c_void, len, PAGE_EXECUTE_READWRITE, &mut old) != 0 };
            if ok {
                unsafe {
                    std::ptr::copy_nonoverlapping(bytes.as_ptr(), site as *mut u8, len);
                    let mut tmp = 0u32;
                    VirtualProtect(site as *const c_void, len, old, &mut tmp);
                    FlushInstructionCache(GetCurrentProcess(), site as *const c_void, len);
                }
            }
            resume_all(threads);
            return if ok { Ok(()) } else { Err("não deu para escrever o desvio no código do jogo".into()) };
        }
        resume_all(threads);
        if Instant::now() > until {
            return Err("uma thread do jogo ficou dentro do ponto do desvio; tente de novo".into());
        }
        std::thread::sleep(Duration::from_millis(5));
    }
}

/// Pausa as threads deste processo, menos a atual.
fn suspend_others() -> Vec<HANDLE> {
    let mut out = Vec::new();
    // SAFETY: percorre o snapshot; cada thread aberta é pausada e guardada para `resume_all`.
    unsafe {
        let pid = GetCurrentProcessId();
        let me = GetCurrentThreadId();
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
        if snap == INVALID_HANDLE_VALUE {
            return out;
        }
        let mut e: THREADENTRY32 = std::mem::zeroed();
        e.dwSize = std::mem::size_of::<THREADENTRY32>() as u32;
        let mut ok = Thread32First(snap, &mut e);
        while ok != 0 {
            if e.th32OwnerProcessID == pid && e.th32ThreadID != me {
                let t = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_QUERY_INFORMATION, 0, e.th32ThreadID);
                if !t.is_null() {
                    if SuspendThread(t) != u32::MAX {
                        out.push(t);
                    } else {
                        CloseHandle(t);
                    }
                }
            }
            ok = Thread32Next(snap, &mut e);
        }
        CloseHandle(snap);
    }
    out
}

fn resume_all(threads: Vec<HANDLE>) {
    for t in threads {
        // SAFETY: threads que nós pausamos.
        unsafe {
            ResumeThread(t);
            CloseHandle(t);
        }
    }
}

fn rip(thread: HANDLE) -> Option<usize> {
    #[repr(C, align(16))]
    struct Aligned(CONTEXT);
    // SAFETY: um CONTEXT alinhado pedindo só os registradores de controle.
    let mut c: Aligned = unsafe { std::mem::zeroed() };
    c.0.ContextFlags = CONTEXT_CONTROL_AMD64;
    (unsafe { GetThreadContext(thread, &mut c.0) } != 0).then_some(c.0.Rip as usize)
}

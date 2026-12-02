/*
 * Carregador do Rafa (d3dcompiler_47.dll)
 *
 * Liga o ScriptHook VI (mods do modo história) nos ports baseados no VIctory sem mudar o port:
 *
 *   1. O Victory NVIDIA (victory.exe) e o RAZDA4A XEN (RAZDA4A_XEN.exe) importam d3dcompiler_47.dll. O Windows procura
 *      essa DLL primeiro na pasta do .exe, então esta cópia, posta ao lado do .exe do port, é carregada junto com ele.
 *      Todas as funções do d3dcompiler de verdade (System32) continuam iguais: cada uma só repassa para a original.
 *   2. Ligado, o carregador troca, na tabela de importações do port, o LoadLibraryExW por uma versão que olha o que foi
 *      carregado. O port carrega o jogo (game_scarlett_master.exe preparado) com LoadLibraryExW antes de rodar qualquer
 *      código dele: nessa hora o carregador chama victory_on_title_mapped do shvi\shvi_core.dll, o mesmo que a
 *      variável VICTORY_LOAD_DLLS do ScriptHook VI faria num port com o ajuste dele.
 *
 * Três mod menus (LAUNCHERDORAFA_MODMENU, que o launcher define):
 *   - "shvi" (ou sem a variável): o Menu do Rafa, pelo ScriptHook VI (<pasta do jogo>\shvi\shvi_core.dll);
 *   - "lrafa": o LRafa Menu, o nosso mod menu no SDK do Z-ROX (<pasta do jogo>\zrox\lrafa_menu.dll: a mesma
 *     zrox_rafa.dll, com o LRafa Menu dentro no lugar do trainer);
 *   - "zrox": o Z-ROX, pela zrox_rafa.dll (<pasta do jogo>\zrox\zrox_rafa.dll), que liga o trainer do Z-ROX de dentro
 *     do port, sem o injetor externo (o Z-ROX.exe que o Windows acusa como cavalo de troia). Mesma entrada:
 *     victory_on_title_mapped.
 *
 * Liga só quando:
 *   - LAUNCHERDORAFA_MODS=1 (o botão MOD MENU do launcher), ou, sem a variável, existe <pasta do jogo>\shvi\mods.on
 *     (teste à mão; o launcher apaga ao instalar o mod menu). LAUNCHERDORAFA_MODS com outro valor: desligado;
 *   - e existe <pasta do jogo>\shvi\shvi_core.dll.
 * Fora disso só repassa o d3dcompiler e não mexe em nada (o port aberto por fora, a pré-compilação de shaders...).
 *
 * O que acontece fica em <pasta do jogo>\shvi\rafa_loader.log.
 *
 * Só modo história: o ScriptHook VI desliga sozinho em modo online ou com anti-cheat (online guard dele).
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <psapi.h>
#include <shellapi.h>
#include <stdarg.h>
#include <stdio.h>
#include <wchar.h>

/* ------------------------------------------------------------------ repasse para o d3dcompiler de verdade */

#define D3D_EXPORTS(X)                                                                                          \
    X(D3DAssemble) X(D3DCompile) X(D3DCompile2) X(D3DCompileFromFile) X(D3DCompressShaders) X(D3DCreateBlob)     \
    X(D3DCreateFunctionLinkingGraph) X(D3DCreateLinker) X(D3DDecompressShaders) X(D3DDisassemble)                \
    X(D3DDisassemble10Effect) X(D3DDisassemble11Trace) X(D3DDisassembleRegion) X(D3DGetBlobPart)                 \
    X(D3DGetDebugInfo) X(D3DGetInputAndOutputSignatureBlob) X(D3DGetInputSignatureBlob)                          \
    X(D3DGetOutputSignatureBlob) X(D3DGetTraceInstructionOffsets) X(D3DLoadModule) X(D3DPreprocess)               \
    X(D3DReadFileToBlob) X(D3DReflect) X(D3DReflectLibrary) X(D3DReturnFailure1) X(D3DSetBlobPart)               \
    X(D3DStripShader) X(D3DWriteBlobToFile) X(DebugSetMute)

/* O endereço de cada função na DLL original. Uma que não existir aponta para Missing (devolve E_NOTIMPL). */
#define X(name) void *p_##name;
D3D_EXPORTS(X)
#undef X

static HRESULT WINAPI Missing(void) { return E_NOTIMPL; }

/* Cada exportação é só um salto para a original: os argumentos ficam intocados nos registradores e na pilha. */
#define X(name)                                                                                                 \
    __attribute__((naked)) void name(void) { __asm__("jmp *p_" #name "(%rip)"); }
D3D_EXPORTS(X)
#undef X

static HMODULE g_real;

static void LoadReal(void) {
    wchar_t path[MAX_PATH];
    UINT n = GetSystemDirectoryW(path, MAX_PATH);
    if (n == 0 || n > MAX_PATH - 24) return;
    wcscat(path, L"\\d3dcompiler_47.dll");
    g_real = LoadLibraryW(path);
#define X(name)                                                                                                 \
    p_##name = g_real ? (void *)GetProcAddress(g_real, #name) : NULL;                                           \
    if (!p_##name) p_##name = (void *)Missing;
    D3D_EXPORTS(X)
#undef X
}

/* ------------------------------------------------------------------ log */

static wchar_t g_gameDir[MAX_PATH];
static wchar_t g_logPath[MAX_PATH];

static void Log(const char *fmt, ...) {
    if (!g_logPath[0]) return;
    FILE *f = _wfopen(g_logPath, L"a");
    if (!f) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    fprintf(f, "%02u:%02u:%02u.%03u ", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds);
    va_list ap;
    va_start(ap, fmt);
    vfprintf(f, fmt, ap);
    va_end(ap);
    fputc('\n', f);
    fclose(f);
}

/* ------------------------------------------------------------------ onde está o jogo */

static BOOL FileExists(const wchar_t *p) {
    DWORD a = GetFileAttributesW(p);
    return a != INVALID_FILE_ATTRIBUTES && !(a & FILE_ATTRIBUTE_DIRECTORY);
}

static void DirOf(wchar_t *path) {
    wchar_t *s = wcsrchr(path, L'\\');
    if (s) *s = 0;
}

/* O game_scarlett_master.exe: o que o port recebeu na linha de comando (o .exe, ou a pasta do jogo), senão subindo
   da pasta do port até 4 níveis (o RAZDA4A XEN fica em <jogo>\RAZDA4A-XEN; o cool_fox em <jogo>\cool_fox\target\release). */
static BOOL FindGameExe(HMODULE self, wchar_t *out) {
    int argc = 0;
    wchar_t **argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    if (argv) {
        for (int i = 1; i < argc; i++) {
            size_t len = wcslen(argv[i]);
            if (len > 4 && len < MAX_PATH && _wcsicmp(argv[i] + len - 4, L".exe") == 0 && FileExists(argv[i])) {
                wchar_t full[MAX_PATH];
                if (GetFullPathNameW(argv[i], MAX_PATH, full, NULL)) {
                    wcscpy(out, full);
                    LocalFree(argv);
                    return TRUE;
                }
            }
            if (len > 2 && len < MAX_PATH - 32) {  // a pasta do jogo (ex.: "--game <pasta>")
                wchar_t cand[MAX_PATH];
                _snwprintf(cand, MAX_PATH, L"%ls\\game_scarlett_master.exe", argv[i]);
                if (FileExists(cand) && GetFullPathNameW(cand, MAX_PATH, out, NULL)) {
                    LocalFree(argv);
                    return TRUE;
                }
            }
        }
        LocalFree(argv);
    }
    wchar_t dir[MAX_PATH];
    GetModuleFileNameW(self, dir, MAX_PATH);
    DirOf(dir);
    for (int up = 0; up < 5; up++) {
        _snwprintf(out, MAX_PATH, L"%ls\\game_scarlett_master.exe", dir);
        if (FileExists(out)) return TRUE;
        DirOf(dir);
    }
    return FALSE;
}

/* ------------------------------------------------------------------ ligar o ScriptHook VI */

typedef struct {
    UINT32 struct_size;
    UINT32 version;
    void *image_base;
    UINT64 image_size;
    const wchar_t *exe_path;
} TitleInfo;

static wchar_t g_gameExe[MAX_PATH];
static wchar_t g_corePath[MAX_PATH];
static BOOL g_zrox;  /* o mod menu escolhido é do SDK do Z-ROX: o Z-ROX ou o LRafa Menu (senão, o ScriptHook VI) */
static BOOL g_lrafa; /* ...e é o LRafa Menu */
static volatile LONG g_started;

/* A data e o tamanho do game_scarlett_master.exe (lidos do arquivo): o que o port mapeia é uma cópia preparada dele,
   com outro nome (victory-image-<hash>.dll) e marcada como DLL, mas com a mesma data e o mesmo tamanho na memória. */
static DWORD g_gameStamp, g_gameSize;

static void ReadGameHeader(void) {
    HANDLE f = CreateFileW(g_gameExe, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return;
    BYTE buf[4096];
    DWORD got = 0;
    if (ReadFile(f, buf, sizeof(buf), &got, NULL) && got >= sizeof(IMAGE_DOS_HEADER)) {
        IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)buf;
        if (dos->e_magic == IMAGE_DOS_SIGNATURE && dos->e_lfanew > 0 && (DWORD)dos->e_lfanew + sizeof(IMAGE_NT_HEADERS64) <= got) {
            IMAGE_NT_HEADERS64 *nt = (IMAGE_NT_HEADERS64 *)(buf + dos->e_lfanew);
            if (nt->Signature == IMAGE_NT_SIGNATURE) {
                g_gameStamp = nt->FileHeader.TimeDateStamp;
                g_gameSize = nt->OptionalHeader.SizeOfImage;
            }
        }
    }
    CloseHandle(f);
}

/* O jogo que o port acabou de mapear: mesma data e tamanho do game_scarlett_master.exe. Sem conseguir ler o .exe:
   um "...-image-....dll" (nome que o VIctory dá à cópia) de mais de 64 MB (as DLLs do jogo são bem menores). */
static BOOL IsTitleImage(HMODULE m, LPCWSTR name) {
    if (!m || m == GetModuleHandleW(NULL)) return FALSE;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)((ULONG_PTR)m & ~(ULONG_PTR)3);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return FALSE;
    IMAGE_NT_HEADERS64 *nt = (IMAGE_NT_HEADERS64 *)((BYTE *)dos + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return FALSE;
    if (g_gameStamp)
        return nt->FileHeader.TimeDateStamp == g_gameStamp && nt->OptionalHeader.SizeOfImage == g_gameSize;
    return name && wcsstr(name, L"-image-") && nt->OptionalHeader.SizeOfImage >= 64u * 1024 * 1024;
}

static void StartHook(HMODULE title) {
    if (InterlockedExchange(&g_started, 1)) return;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)title;
    IMAGE_NT_HEADERS64 *nt = (IMAGE_NT_HEADERS64 *)((BYTE *)dos + dos->e_lfanew);
    Log("jogo mapeado em %p (%lu bytes, data do PE %08lX)", (void *)title, (unsigned long)nt->OptionalHeader.SizeOfImage,
        (unsigned long)nt->FileHeader.TimeDateStamp);

    // criar veículos: no ScriptHook VI fica atrás desta variável (confirmado no jogo pelo autor em 27/11/2026)
    if (!g_zrox) SetEnvironmentVariableW(L"SHVI_EXPERIMENTAL_VEHICLE", L"1");
    const char *what = g_lrafa ? "lrafa_menu.dll" : g_zrox ? "zrox_rafa.dll" : "shvi_core.dll";
    HMODULE core = LoadLibraryW(g_corePath);
    if (!core) {
        Log("%s não carregou (erro %lu): o jogo segue sem mods", what, GetLastError());
        return;
    }
    typedef int(__cdecl * OnTitle)(const TitleInfo *);
    OnTitle onTitle = (OnTitle)(void *)GetProcAddress(core, "victory_on_title_mapped");
    if (!onTitle) {
        Log("%s sem victory_on_title_mapped: o jogo segue sem mods", what);
        return;
    }
    TitleInfo info = {sizeof(TitleInfo), 1, title, nt->OptionalHeader.SizeOfImage, g_gameExe};
    int rc = onTitle(&info);
    Log(g_lrafa  ? "victory_on_title_mapped devolveu %d (0 = LRafa Menu ligado; detalhes em zrox\\lrafa_menu.log)"
        : g_zrox ? "victory_on_title_mapped devolveu %d (0 = Z-ROX ligado; detalhes em zrox\\zrox_rafa.log)"
                 : "victory_on_title_mapped devolveu %d (0 = ScriptHook VI ligado; detalhes em shvi\\shvi.log)", rc);
}

/* ------------------------------------------------------------------ troca do LoadLibraryExW do port */

typedef HMODULE(WINAPI *LoadLibraryExW_t)(LPCWSTR, HANDLE, DWORD);
static LoadLibraryExW_t g_realLoadLibraryExW;

static HMODULE WINAPI HookLoadLibraryExW(LPCWSTR name, HANDLE file, DWORD flags) {
    HMODULE m = g_realLoadLibraryExW(name, file, flags);
    if (!m || g_started) return m;
    // LOAD_LIBRARY_AS_DATAFILE / AS_IMAGE_RESOURCE: só leitura, não é o jogo sendo mapeado para rodar
    if (flags & (LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_DATAFILE_EXCLUSIVE | LOAD_LIBRARY_AS_IMAGE_RESOURCE)) return m;
    static volatile LONG logged;
    if (name && wcsstr(name, L"-image-") && InterlockedIncrement(&logged) <= 12) Log("port carregou %ls", name);
    if (IsTitleImage(m, name)) StartHook(m);
    return m;
}

/* Troca a entrada LoadLibraryExW na tabela de importações do .exe do port. Devolve quantas trocou. */
static int PatchImports(void) {
    BYTE *base = (BYTE *)GetModuleHandleW(NULL);
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    IMAGE_NT_HEADERS64 *nt = (IMAGE_NT_HEADERS64 *)(base + dos->e_lfanew);
    IMAGE_DATA_DIRECTORY dir = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!dir.VirtualAddress) return 0;
    int patched = 0;
    for (IMAGE_IMPORT_DESCRIPTOR *d = (IMAGE_IMPORT_DESCRIPTOR *)(base + dir.VirtualAddress); d->Name; d++) {
        if (!d->OriginalFirstThunk) continue;
        IMAGE_THUNK_DATA64 *names = (IMAGE_THUNK_DATA64 *)(base + d->OriginalFirstThunk);
        IMAGE_THUNK_DATA64 *slots = (IMAGE_THUNK_DATA64 *)(base + d->FirstThunk);
        for (; names->u1.AddressOfData; names++, slots++) {
            if (IMAGE_SNAP_BY_ORDINAL64(names->u1.Ordinal)) continue;
            IMAGE_IMPORT_BY_NAME *ibn = (IMAGE_IMPORT_BY_NAME *)(base + names->u1.AddressOfData);
            if (strcmp((const char *)ibn->Name, "LoadLibraryExW") != 0) continue;
            DWORD old;
            if (!VirtualProtect(&slots->u1.Function, sizeof(void *), PAGE_READWRITE, &old)) continue;
            if (!g_realLoadLibraryExW) g_realLoadLibraryExW = (LoadLibraryExW_t)(ULONG_PTR)slots->u1.Function;
            slots->u1.Function = (ULONG_PTR)HookLoadLibraryExW;
            VirtualProtect(&slots->u1.Function, sizeof(void *), old, &old);
            patched++;
        }
    }
    return patched;
}

/* Os módulos já carregados no processo: o jogo entre eles? (K32EnumProcessModules, do kernel32 desde o Windows 7) */
static BOOL ScanLoaded(void) {
    HMODULE mods[1024];
    DWORD need = 0;
    if (!K32EnumProcessModules(GetCurrentProcess(), mods, sizeof(mods), &need)) return FALSE;
    DWORD n = need / sizeof(HMODULE);
    if (n > 1024) n = 1024;
    for (DWORD i = 0; i < n; i++) {
        wchar_t name[MAX_PATH];
        if (!GetModuleFileNameW(mods[i], name, MAX_PATH)) name[0] = 0;
        if (IsTitleImage(mods[i], name)) {
            StartHook(mods[i]);
            return TRUE;
        }
    }
    return FALSE;
}

static DWORD WINAPI ScanThread(LPVOID unused) {
    (void)unused;
    if (ScanLoaded()) Log("o jogo já estava mapeado quando o carregador entrou");
    return 0;
}

/* ------------------------------------------------------------------ entrada */

static void Setup(HMODULE self) {
    wchar_t env[8];
    DWORD n = GetEnvironmentVariableW(L"LAUNCHERDORAFA_MODS", env, 8);
    BOOL fromLauncher = n > 0 && n < 8;
    if (fromLauncher && wcscmp(env, L"1") != 0) return;  // o launcher abriu sem o mod menu

    if (!FindGameExe(self, g_gameExe)) return;  // sem jogo achado: só repassa
    wcscpy(g_gameDir, g_gameExe);
    DirOf(g_gameDir);
    if (!fromLauncher) {  // aberto sem o launcher: só com shvi\mods.on (teste manual)
        wchar_t on[MAX_PATH];
        _snwprintf(on, MAX_PATH, L"%ls\\shvi\\mods.on", g_gameDir);
        if (!FileExists(on)) return;
    }
    wchar_t menu[16];
    DWORD m = GetEnvironmentVariableW(L"LAUNCHERDORAFA_MODMENU", menu, 16);
    g_lrafa = m > 0 && m < 16 && _wcsicmp(menu, L"lrafa") == 0;
    g_zrox = g_lrafa || (m > 0 && m < 16 && _wcsicmp(menu, L"zrox") == 0);
    const wchar_t *folder = g_zrox ? L"zrox" : L"shvi";
    _snwprintf(g_corePath, MAX_PATH,
               g_lrafa  ? L"%ls\\zrox\\lrafa_menu.dll"
               : g_zrox ? L"%ls\\zrox\\zrox_rafa.dll"
                        : L"%ls\\shvi\\shvi_core.dll",
               g_gameDir);
    if (!FileExists(g_corePath)) return;  // o mod menu escolhido não está instalado: só repassa
    _snwprintf(g_logPath, MAX_PATH, L"%ls\\%ls\\rafa_loader.log", g_gameDir, folder);

    wchar_t host[MAX_PATH];
    GetModuleFileNameW(NULL, host, MAX_PATH);
    Log("---- Carregador do Rafa: %ls (processo %lu)", host, (unsigned long)GetCurrentProcessId());
    ReadGameHeader();
    Log("jogo: %ls (data do PE %08lX, %lu bytes na memória)", g_gameExe, (unsigned long)g_gameStamp, (unsigned long)g_gameSize);
    int patched = PatchImports();
    Log(patched ? "LoadLibraryExW do port trocado (%d): esperando o jogo ser mapeado"
                : "o port não importa LoadLibraryExW (%d): sem mods nesta versão do port",
        patched);
    // o jogo já estava mapeado quando o carregador entrou (um port que carrega o d3dcompiler_47 depois): liga agora
    // em vez de esperar um LoadLibraryExW que não vem mais
    // (numa linha à parte: aqui ainda é o DllMain, e carregar o shvi_core.dll dentro dele travaria o carregamento)
    HANDLE t = CreateThread(NULL, 0, ScanThread, NULL, 0, NULL);
    if (t) CloseHandle(t);
}

BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID reserved) {
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        LoadReal();
        Setup(self);
    }
    return TRUE;
}

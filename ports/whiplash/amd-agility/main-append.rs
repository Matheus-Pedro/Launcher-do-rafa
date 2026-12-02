// ---- Launcher do Rafa: o Direct3D 12 novo da Microsoft (Agility SDK 1.614) da pasta D3D12 ao lado do victory.exe,
// como o Whiplash-NVIDIA (apps/victory/src/main.rs dele). O pacote do launcher traz o D3D12\D3D12Core.dll 1.614; o
// Windows só usa o dele quando o próprio é mais velho (o do Windows 10 para no shader model 6.5).

/// A versão do Agility SDK que este programa pede (a do D3D12Core.dll que vai junto).
#[cfg(windows)]
#[unsafe(no_mangle)]
#[used]
#[allow(non_upper_case_globals)]
pub static D3D12SDKVersion: u32 = 614;

/// O valor do `D3D12SDKPath`: um ponteiro para uma string C.
#[cfg(windows)]
#[repr(transparent)]
pub struct RafaSdkPath(*const std::ffi::c_char);

// SAFETY: aponta para uma string constante.
#[cfg(windows)]
unsafe impl Sync for RafaSdkPath {}

/// Onde está o D3D12Core.dll, a partir da pasta do victory.exe.
#[cfg(windows)]
#[unsafe(no_mangle)]
#[used]
#[allow(non_upper_case_globals)]
pub static D3D12SDKPath: RafaSdkPath = RafaSdkPath(c".\\D3D12\\".as_ptr());

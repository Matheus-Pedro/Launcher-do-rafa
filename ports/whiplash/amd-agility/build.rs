//! Launcher do Rafa: victory.exe exporta `D3D12SDKVersion` e `D3D12SDKPath` (main.rs), como o Whiplash-NVIDIA: o
//! Direct3D 12 do Windows lê os dois do executável e carrega o runtime novo da Microsoft (Agility SDK) da pasta
//! `D3D12\` ao lado dele. Sem isso, no Windows 10 (shader model até 6.5) o jogo fechava no começo (+0xb5a5f8).
fn main() {
    if std::env::var("CARGO_CFG_TARGET_ENV").as_deref() == Ok("msvc") {
        println!("cargo:rustc-link-arg-bins=/EXPORT:D3D12SDKVersion,DATA");
        println!("cargo:rustc-link-arg-bins=/EXPORT:D3D12SDKPath,DATA");
    }
}

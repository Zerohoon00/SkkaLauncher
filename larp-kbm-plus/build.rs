fn main() {
    let dir = std::env::var("CARGO_MANIFEST_DIR").unwrap();
    let def_path = std::path::Path::new(&dir).join("xinput1_4.def");
    println!("cargo:rerun-if-changed=xinput1_4.def");
    let target_env = std::env::var("CARGO_CFG_TARGET_ENV").unwrap_or_default();
    if target_env == "msvc" {
        println!("cargo:rustc-cdylib-link-arg=/DEF:{}", def_path.display());
    } else {
        // GNU ld / lld accepts a .def file directly as an input argument
        println!("cargo:rustc-cdylib-link-arg={}", def_path.display());
    }
}

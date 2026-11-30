fn main() {
    println!("cargo:rerun-if-changed=installer.rc");
    println!("cargo:rerun-if-changed=installer.manifest");
    println!("cargo:rerun-if-changed=../wapfast.ico");
    println!("cargo:rerun-if-env-changed=WAPFAST_SETUP_VERSION");

    if std::env::var("CARGO_CFG_TARGET_OS").is_ok_and(|target| target == "windows") {
        let version = std::env::var("WAPFAST_SETUP_VERSION")
            .ok()
            .filter(|version| !version.is_empty())
            .unwrap_or_else(|| env!("CARGO_PKG_VERSION").to_string());
        let numeric = version.split('-').next().unwrap_or("0.0.0");
        let mut parts: Vec<u64> = numeric
            .split('.')
            .map(|part| part.parse().expect("numeric setup version"))
            .collect();
        while parts.len() < 4 {
            parts.push(0);
        }
        let file_version = parts[..4]
            .iter()
            .map(u64::to_string)
            .collect::<Vec<_>>()
            .join(",");
        embed_resource::compile(
            "installer.rc",
            &[
                format!("WAPFAST_FILEVERSION={file_version}"),
                format!("WAPFAST_VERSION=\"{version}\""),
            ],
        )
        .manifest_optional()
        .unwrap();
    }
}

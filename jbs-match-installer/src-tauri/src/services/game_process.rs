#[cfg(target_os = "windows")]
const BAZAAR_PROCESS_NAME: &str = "TheBazaar.exe";

#[cfg(target_os = "windows")]
fn is_bazaar_running() -> Result<bool, String> {
    crate::services::process_snapshot::process_is_running(BAZAAR_PROCESS_NAME)
}

#[cfg(target_os = "macos")]
fn is_bazaar_running() -> Result<bool, String> {
    let output = std::process::Command::new("pgrep")
        .args(["-x", "The Bazaar"])
        .output()
        .map_err(|err| format!("Failed to inspect The Bazaar process state: {err}"))?;

    match output.status.code() {
        Some(0) => Ok(true),
        Some(1) => Ok(false),
        _ => Err("Failed to inspect The Bazaar process state.".to_string()),
    }
}

/// Cross-platform best-effort check used by destructive flows that need to
/// avoid touching files the in-game mod still has open.
pub(crate) fn is_bazaar_running_best_effort() -> bool {
    #[cfg(any(target_os = "macos", target_os = "windows"))]
    {
        is_bazaar_running().unwrap_or(false)
    }

    #[cfg(not(any(target_os = "macos", target_os = "windows")))]
    {
        false
    }
}

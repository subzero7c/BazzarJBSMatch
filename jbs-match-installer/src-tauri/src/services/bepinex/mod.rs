mod payload;
mod trampoline;
mod zip_archive;

pub(crate) use payload::{payload_root_relative_paths, remove_dir_with_retry};
pub(crate) use trampoline::{
    install_trampoline, is_trampolined, read_launch_mode_marker, uninstall_trampoline,
    write_launch_mode_marker, LaunchMode, MARKER_FILE,
};
pub(crate) use zip_archive::read_bundled_bpp_version;

use std::path::Path;
use tauri::Manager;

use super::{debug_error, debug_log};

pub fn install_bepinex(
    app: tauri::AppHandle,
    steam_path: String,
    game_path: String,
) -> Result<(), String> {
    let game_path = Path::new(&game_path);
    let preserved_jbs_config =
        payload::preserve_file_if_exists(game_path, payload::JBS_CONFIG_RELATIVE_PATH)?;
    #[cfg(not(target_os = "macos"))]
    let _ = &steam_path;
    #[cfg(target_os = "macos")]
    if !steam_path.trim().is_empty() {
        crate::services::steam::prepare_steam_for_launch_option_update(
            Path::new(&steam_path),
            true,
        )?;
    }
    let install_backup = payload::prepare_install_target(game_path)?;

    let install_result = (|| -> Result<(), String> {
        debug_log!("Reading bundled BepInEx.zip...");
        let relative_zip_path = zip_archive::bundled_zip_relative_path();
        let resource_path = app
            .path()
            .resource_dir()
            .map_err(|err| err.to_string())?
            .join(relative_zip_path);
        let zip_bytes = std::fs::read(&resource_path).map_err(|err| {
            debug_error!("Cannot read bundled BepInEx.zip: {err}");
            format!("Cannot read bundled BepInEx.zip: {err}")
        })?;

        debug_log!("Extracting BepInEx...");
        let _extracted = zip_archive::extract_zip(&zip_bytes, game_path)?;
        debug_log!("Extracted {} files.", _extracted.len());

        #[cfg(target_os = "macos")]
        {
            let script_path = game_path.join("run_bepinex.sh");
            crate::services::vdf::ensure_launcher_executable(&script_path)?;
            debug_log!("Marked {} as executable.", script_path.display());
        }

        Ok(())
    })();

    let restore_result = preserved_jbs_config
        .as_ref()
        .map(|preserved| payload::restore_preserved_file(game_path, preserved))
        .transpose();

    let final_result = match (install_result, restore_result) {
        (Ok(()), Ok(_)) => Ok(()),
        (Err(install_err), Ok(_)) => Err(install_err),
        (Ok(()), Err(restore_err)) => Err(restore_err),
        (Err(install_err), Err(restore_err)) => Err(format!(
            "{install_err}; additionally failed to restore preserved config: {restore_err}"
        )),
    };

    match final_result {
        Ok(()) => Ok(()),
        Err(err) => match install_backup.restore(game_path) {
            Ok(()) => Err(err),
            Err(rollback_err) => Err(format!(
                "{err}; additionally failed to restore previous payload: {rollback_err}"
            )),
        },
    }
}

pub fn uninstall_bpp(
    _app: tauri::AppHandle,
    _steam_path: String,
    game_path: String,
) -> Result<(), String> {
    let game_path = Path::new(&game_path);
    payload::ensure_valid_game_path(game_path)?;

    if crate::services::game_process::is_bazaar_running_best_effort() {
        return Err(
            "uninstall_game_running: The Bazaar is running. Close the game before uninstalling."
                .to_string(),
        );
    }

    #[cfg(target_os = "macos")]
    if !_steam_path.trim().is_empty() {
        crate::services::steam::prepare_steam_for_launch_option_update(
            Path::new(&_steam_path),
            false,
        )?;
    }

    let keep_shared_bootstrap = payload::has_third_party_plugins(game_path);

    // Restore the vanilla bundle only when BPP is the last installed plugin. If
    // another mod remains, the trampoline / launch options are shared BepInEx
    // bootstrap state and removing them would disable that mod.
    if !keep_shared_bootstrap {
        // Call uninstall_trampoline UNCONDITIONALLY (not gated on is_trampolined):
        // it self-classifies — a no-op when already vanilla, a restore when a
        // `.orig` exists, and a hard error in the broken stub-without-backup state.
        // If this fails, abort so we never strand a stubbed bundle whose `.orig`
        // we then can't recover. No-op off macOS.
        trampoline::uninstall_trampoline(game_path)?;
    }

    if keep_shared_bootstrap {
        payload::uninstall_payload_preserving_shared_dependencies(game_path)?;
    } else {
        payload::uninstall_payload(game_path)?;
    }

    if !keep_shared_bootstrap {
        trampoline::remove_launch_mode_marker(game_path)?;

        #[cfg(target_os = "macos")]
        {
            if !_steam_path.trim().is_empty() {
                crate::services::vdf::clear_launch_options_for_steam(Path::new(&_steam_path))?;
            }
        }
    }

    debug_log!(
        "Uninstalled Bazaar payload from {}",
        game_path.display()
    );
    Ok(())
}

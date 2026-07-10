import { useState } from "react";
import { PageShell } from "../components/ui/PageShell";
import { InstallActionsPanel } from "../features/install/InstallActionsPanel";
import { InstallConfirmModal } from "../features/install/InstallConfirmModal";
import { InstallStatusPanel } from "../features/install/InstallStatusPanel";
import { UninstallConfirmModal } from "../features/install/UninstallConfirmModal";
import { useInstallPage } from "../features/install/useInstallPage";
import { useI18n } from "../i18n/LocaleProvider";

export default function Install() {
  const { t } = useI18n();
  const page = useInstallPage();
  const [showInstallModal, setShowInstallModal] = useState(false);
  const [showUninstallModal, setShowUninstallModal] = useState(false);
  const [installAcknowledged, setInstallAcknowledged] = useState(false);
  const [compatOptIn, setCompatOptIn] = useState(false);
  const primaryMode: "install" | "reinstall" | "launch" = !page.state.mod_state
    .installed
    ? "install"
    : page.state.mod_state.version_matches
      ? "launch"
      : "reinstall";

  const openInstallModal = () => {
    setShowInstallModal(true);
    setInstallAcknowledged(false);
    // Seed the checkbox from the current desired mode: forced (checked + locked) on
    // macOS 27+, the persisted choice on <= 26, off elsewhere.
    setCompatOptIn(page.state.compat.desired);
  };

  const confirmInstall = async () => {
    const installed = await page.install(compatOptIn);
    if (installed) {
      setShowInstallModal(false);
      setInstallAcknowledged(false);
    }
  };

  const confirmUninstall = async () => {
    const uninstalled = await page.uninstall();
    if (uninstalled) setShowUninstallModal(false);
  };

  return (
    <PageShell
      eyebrow="Install"
      title={t("installTitle")}
      action={
        <div className="cinzel text-xs tracking-wider text-[rgba(232,200,122,0.9)] border-l border-[rgba(200,148,55,0.35)] pl-4">
          {t("installQqGroup", { group: "1056158746" })}
        </div>
      }
    >
      <div className="grid grid-cols-12 gap-8 w-full">
        <InstallStatusPanel page={page} />
        <InstallActionsPanel
          page={page}
          primaryMode={primaryMode}
          onOpenInstallModal={openInstallModal}
          onOpenUninstallModal={() => setShowUninstallModal(true)}
        />
      </div>

      {showInstallModal && (
        <InstallConfirmModal
          page={page}
          installAcknowledged={installAcknowledged}
          onAcknowledgedChange={setInstallAcknowledged}
          compat={page.state.compat}
          compatOptIn={compatOptIn}
          onCompatOptInChange={setCompatOptIn}
          onClose={() => setShowInstallModal(false)}
          onConfirm={confirmInstall}
        />
      )}

      {showUninstallModal && (
        <UninstallConfirmModal
          page={page}
          onClose={() => setShowUninstallModal(false)}
          onConfirm={confirmUninstall}
        />
      )}
    </PageShell>
  );
}

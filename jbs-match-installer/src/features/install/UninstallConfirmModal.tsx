import { AlertTriangle, Loader2, Trash2, X } from 'lucide-react';
import { Dialog } from '../../components/ui/Dialog';
import { useI18n } from '../../i18n/LocaleProvider';
import type { useInstallPage } from './useInstallPage';

type InstallPage = ReturnType<typeof useInstallPage>;

export function UninstallConfirmModal({
  page,
  onClose,
  onConfirm
}: {
  page: InstallPage;
  onClose: () => void;
  onConfirm: () => void | Promise<void>;
}) {
  const { t } = useI18n();
  const uninstalling = page.action === 'uninstall';
  const close = () => {
    if (!uninstalling) onClose();
  };

  return (
    <Dialog onClose={close} labelledBy="uninstall-modal-title">
      <div className="bg-[#0b0906] border border-[rgba(190,80,80,0.28)] rounded-[4px] shadow-[0_24px_64px_rgba(0,0,0,0.5)] w-full max-w-md mx-4 relative">
        <div className="flex justify-between items-center px-5 py-4 border-b border-[rgba(190,80,80,0.2)] bg-[rgba(160,50,50,0.06)]">
          <div className="flex items-center gap-3">
            <Trash2 size={18} className="text-[rgba(232,150,150,0.9)]" />
            <h2
              id="uninstall-modal-title"
              className="cinzel text-[1.1rem] text-[#e8dcc8] m-0 tracking-wider"
            >
              {t('uninstallModalTitle')}
            </h2>
          </div>
          <button
            type="button"
            onClick={close}
            disabled={uninstalling}
            className="text-[rgba(200,170,120,0.72)] hover:text-[#e8dcc8] transition-colors disabled:opacity-40"
            aria-label={t('close')}
          >
            <X size={20} />
          </button>
        </div>

        <div className="p-6 flex flex-col gap-5">
          <div className="flex items-start gap-3 p-4 border border-[rgba(232,150,150,0.22)] rounded-[4px] bg-[rgba(160,50,50,0.08)]">
            <AlertTriangle size={18} className="mt-0.5 shrink-0 text-[rgba(232,150,150,0.92)]" />
            <p className="m-0 text-[13px] leading-relaxed text-[rgba(232,220,210,0.86)]">
              {t('uninstallModalBody')}
            </p>
          </div>

          <div className="flex flex-col gap-2">
            <span className="cinzel text-[10px] tracking-widest uppercase text-[rgba(200,170,120,0.72)]">
              {t('gamePathHeading')}
            </span>
            <code className="selectable break-all rounded-[3px] border border-[rgba(200,148,55,0.14)] bg-[rgba(200,148,55,0.04)] px-3 py-2 text-xs text-[rgba(232,220,194,0.8)]">
              {page.state.selected_game_path ?? t('notSelected')}
            </code>
          </div>

          <ul className="m-0 pl-5 flex flex-col gap-2 text-xs leading-relaxed text-[rgba(210,195,170,0.78)]">
            <li>{t('uninstallRemovesOwnedFiles')}</li>
            <li>{t('uninstallPreservesOtherMods')}</li>
            <li>{t('uninstallCloseGameNotice')}</li>
          </ul>

          {(page.error || page.message) && (
            <p
              role={page.error ? 'alert' : 'status'}
              className={`m-0 text-xs selectable ${page.error ? 'text-[#d96d6d]' : 'text-[#6dd9a0]'}`}
            >
              {page.error ?? page.message}
            </p>
          )}

          <div className="flex justify-end gap-3 pt-2">
            <button
              type="button"
              onClick={close}
              disabled={uninstalling}
              className="px-5 py-2 bg-[rgba(200,148,55,0.04)] border border-[rgba(180,130,48,0.2)] rounded-sm hover:bg-[rgba(200,148,55,0.1)] transition-colors text-sm text-[#e8dcc8] disabled:opacity-40"
            >
              {t('cancel')}
            </button>
            <button
              type="button"
              disabled={uninstalling || !page.state.actions.can_uninstall}
              onClick={onConfirm}
              className="min-w-28 px-5 py-2 rounded-sm text-sm cinzel font-bold tracking-wider transition-colors bg-[rgba(160,50,50,0.2)] border border-[rgba(210,90,90,0.34)] text-[rgba(245,205,205,0.95)] hover:bg-[rgba(180,55,55,0.3)] disabled:opacity-40 flex items-center justify-center gap-2"
            >
              {uninstalling ? <Loader2 size={15} className="animate-spin" /> : <Trash2 size={15} />}
              {uninstalling ? t('uninstalling') : t('confirmUninstall')}
            </button>
          </div>
        </div>
      </div>
    </Dialog>
  );
}

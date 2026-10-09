import type { RefObject } from "react";
import { memo, useEffect, useState } from "react";

// Modulo da grade: so o espaco onde o processo principal poe a view do Shello (o Resumo,
// /?embed#resumo). O DOM aparece quando a view nao esta ali: edicao da grade, Shello fora do
// ar, modo gaveta ou fora do Electron.
export const ShelloModule = memo(function ShelloModule({
  slotRef,
  editMode,
  editPreview,
  offline,
  drawerMode,
  url,
  onRetry,
  onConfigure,
}: {
  slotRef: RefObject<HTMLDivElement | null>;
  editMode: boolean;
  editPreview: string | null;
  offline: boolean;
  drawerMode: boolean;
  url: string;
  onRetry: () => Promise<boolean>;
  onConfigure: () => void;
}) {
  const inElectron = navigator.userAgent.includes("Electron");
  const [checking, setChecking] = useState(false);
  const [stillDown, setStillDown] = useState(false);

  // Voltou (ou caiu de novo): o "ainda fora do ar" do ultimo clique nao vale mais
  useEffect(() => setStillDown(false), [offline]);

  const retry = async () => {
    if (checking) return;
    setChecking(true);
    setStillDown(false);
    try {
      setStillDown(!(await onRetry()));
    } finally {
      setChecking(false);
    }
  };

  const showOffline = inElectron && offline && !drawerMode;
  const notice = drawerMode
    ? {
        title: "Shello na gaveta lateral",
        text: "Este módulo está configurado para abrir pela aba na borda da tela.",
      }
    : !inElectron
      ? {
          title: "Shello",
          text: "O painel carrega apenas dentro do aplicativo Electron.",
        }
      : offline
        ? {
            title: "Shello fora do ar",
            text: `Nada respondeu em ${url.replace(/^https?:\/\//, "")}. Rode "shello" no terminal: o módulo volta sozinho quando o servidor subir.`,
          }
        : null;

  return (
    <div className="module-content shello-module">
      <div className="shello-slot" ref={slotRef}>
        {editMode && (
          <>
            {editPreview && (
              <img src={editPreview} alt="" className="embedded-web-preview" />
            )}
            <div className="embedded-web-edit-shield" aria-hidden="true" />
          </>
        )}
        {!editMode && notice && (
          <div className={`shello-notice${showOffline ? " is-offline" : ""}`}>
            <span className="shello-notice-mark" aria-hidden="true">
              &gt;_
            </span>
            <div className="shello-notice-body">
              <strong>{notice.title}</strong>
              <span className="shello-notice-text">{notice.text}</span>
              {showOffline && (
                <span
                  className={`shello-notice-status${stillDown ? " is-down" : ""}`}
                  role="status"
                >
                  <i aria-hidden="true" />
                  {checking
                    ? "Procurando o servidor…"
                    : stillDown
                      ? "Ainda fora do ar. Sigo verificando sozinho."
                      : "Verificando a cada 5 segundos"}
                </span>
              )}
            </div>
            <div className="shello-notice-actions">
              {showOffline && (
                <button
                  type="button"
                  className="is-primary"
                  onClick={retry}
                  disabled={checking}
                >
                  <svg
                    viewBox="0 0 24 24"
                    aria-hidden="true"
                    className={checking ? "is-spinning" : undefined}
                  >
                    <path d="M20 12a8 8 0 1 1-2.34-5.66M20 4v5h-5" />
                  </svg>
                  Recarregar
                </button>
              )}
              <button type="button" onClick={onConfigure}>
                Configurar
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
});

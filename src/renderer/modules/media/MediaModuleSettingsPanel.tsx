import {
  MEDIA_APPS,
  type MediaAppId,
} from "../../../shared/mediaApps";
import type { MediaDockPosition } from "../../../shared/contracts";

const DOCK_POSITIONS: Array<{
  id: MediaDockPosition;
  label: string;
}> = [
  { id: "bottom", label: "Embaixo" },
  { id: "top", label: "Em cima" },
  { id: "left", label: "Esquerda" },
  { id: "right", label: "Direita" },
];

export function MediaModuleSettingsPanel({
  hiddenAppIds,
  dockPosition,
  onToggleApp,
  onDockPositionChange,
}: {
  hiddenAppIds: MediaAppId[];
  dockPosition: MediaDockPosition;
  onToggleApp: (appId: MediaAppId, visible: boolean) => void;
  onDockPositionChange: (position: MediaDockPosition) => void;
}) {
  const visibleCount = MEDIA_APPS.length - hiddenAppIds.length;

  return (
    <>
      <section className="setting-group">
        <h3>Posicao da barra</h3>
        <p className="muted">
          Escolha onde os atalhos da Smart TV aparecem dentro do modulo.
        </p>
        <div
          className="segmented media-dock-position-segmented"
          role="group"
          aria-label="Posicao da barra"
        >
          {DOCK_POSITIONS.map((position) => (
            <button
              key={position.id}
              type="button"
              className={dockPosition === position.id ? "selected" : ""}
              aria-pressed={dockPosition === position.id}
              onClick={() => onDockPositionChange(position.id)}
            >
              {position.label}
            </button>
          ))}
        </div>
      </section>
      <section className="setting-group">
        <h3>Apps no dock</h3>
        <p className="muted">
          Escolha quais apps aparecem no dock. Apps desativados sao descarregados
          da memoria e param de reproduzir, mas o login e mantido.
        </p>
      </section>
      <section className="setting-group module-setting-list">
        {MEDIA_APPS.map((app) => {
          const visible = !hiddenAppIds.includes(app.id);
          const isLastVisible = visible && visibleCount <= 1;

          return (
            <label key={app.id}>
              <span>{app.label}</span>
              <input
                type="checkbox"
                checked={visible}
                disabled={isLastVisible}
                title={
                  isLastVisible
                    ? "Pelo menos um app precisa ficar visivel no dock."
                    : undefined
                }
                onChange={(event) =>
                  onToggleApp(app.id, event.target.checked)
                }
              />
            </label>
          );
        })}
      </section>
    </>
  );
}

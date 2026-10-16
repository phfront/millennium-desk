import { memo, useRef, useState } from "react";
import {
  SCENES_IN_CARD,
  resolveDevices,
  voiceStatus,
  type AudioControlSettings,
  type AudioScene,
} from "../../../shared/audioControl";
import type { SoundboardSettings } from "../../../shared/contracts";
import { SoundPopover } from "../soundboard/SoundPopover";
import { SoundName } from "../soundboard/SoundTileParts";
import { soundTileStyle } from "../soundboard/soundLook";
import { audioAlerts } from "./alerts";
import { useAudioState } from "./audioStore";
import { ChevronIcon, MicIcon, GearIcon } from "./icons";
import { sceneMatches, sceneSummary } from "./sceneLogic";

/**
 * Quadradinho de cenas (docs/mocks/cenas-compactas.html, opcao 1): a barra com o mute da voz e a engrenagem do Controle e, embaixo, as cenas
 * a um toque, no estilo dos botoes dos Sons. Com mais de SCENES_IN_CARD cenas, o ultimo botao vira
 * um select com as que sobraram.
 */
export const ScenesModule = memo(function ScenesModule({
  settings,
  soundboard,
  onApplyScene,
  onToggleMute,
  onOpenControl,
}: {
  settings: AudioControlSettings;
  soundboard: SoundboardSettings;
  onApplyScene: (scene: AudioScene) => void;
  onToggleMute: () => void;
  onOpenControl: () => void;
}) {
  const state = useAudioState();
  const devices = resolveDevices(state, settings);
  const voice = voiceStatus(devices);
  const active = settings.scenes.find((scene) => scene.id === settings.activeSceneId);
  const activeMatches = sceneMatches(active, state, settings, soundboard);
  const alerts = audioAlerts(state, settings, active);

  const hasSelect = settings.scenes.length > SCENES_IN_CARD;
  const fixed = hasSelect ? settings.scenes.slice(0, SCENES_IN_CARD - 1) : settings.scenes;
  const overflow = hasSelect ? settings.scenes.slice(SCENES_IN_CARD - 1) : [];

  // O select mostra a ultima cena dele que esteve ativa (ou a primeira das que sobraram)
  const [slotId, setSlotId] = useState<string>();
  const activeInOverflow = overflow.find((scene) => scene.id === settings.activeSceneId);
  if (activeInOverflow && activeInOverflow.id !== slotId) setSlotId(activeInOverflow.id);
  const slot = overflow.find((scene) => scene.id === slotId) ?? overflow[0];

  const slotRef = useRef<HTMLDivElement>(null);
  const [pickerAnchor, setPickerAnchor] = useState<DOMRect | null>(null);
  // O toque na seta com a lista aberta ja fecha a lista (toque fora): o click nao pode reabrir
  const pickerOpenAtPress = useRef(false);

  const tileProps = (scene: AudioScene) => {
    const on = scene.id === settings.activeSceneId;
    return {
      on,
      className: ["scene-tile", on ? "scene-tile--active" : ""].filter(Boolean).join(" "),
      style: soundTileStyle(scene.color, scene.color2),
      title: sceneSummary(scene, state),
    };
  };

  const tileFace = (scene: AudioScene, on: boolean) => (
    <>
      <SoundName name={scene.name} className="sound-tile-name scene-tile-name" />
      {on && !activeMatches && (
        <span className="scene-tile-dot" role="img" aria-label="ajustada" title="Ajustada depois de aplicada" />
      )}
    </>
  );

  return (
    <div className="module-content scenes-module">
      <div className="scenes-head">
        <span className="scenes-title">Cenas</span>
        {state.available && devices.mic && (
          <button
            type="button"
            className={["scenes-icon-button", "scenes-mic", voice.muted ? "scenes-mic--muted" : ""]
              .filter(Boolean)
              .join(" ")}
            aria-pressed={voice.muted}
            aria-label={voice.muted ? "Ligar minha voz" : "Mutar minha voz"}
            title={`${voice.muted ? "Ligar" : "Mutar"} minha voz${settings.hotkeys.mute ? ` (${settings.hotkeys.mute.replace("Control", "Ctrl")})` : ""}`}
            onClick={onToggleMute}
          >
            <MicIcon muted={voice.muted} />
          </button>
        )}
        <button
          type="button"
          className={["scenes-icon-button", alerts.length > 0 ? "scenes-icon-button--alert" : ""]
            .filter(Boolean)
            .join(" ")}
          aria-label={alerts.length > 0 ? "Abrir o controle de áudio: há um aviso" : "Abrir o controle de áudio"}
          title={`${alerts.length > 0 ? "Ver aviso no Controle" : "Controle"}${settings.hotkeys.open ? ` (${settings.hotkeys.open.replace("Control", "Ctrl")})` : ""}`}
          onClick={onOpenControl}
        >
          <GearIcon />
        </button>
      </div>

      {!state.available ? (
        <button type="button" className="scenes-empty" onClick={onOpenControl}>
          <strong>Controle de áudio indisponível</strong>
          <span>{state.error ?? "Carregando..."}</span>
        </button>
      ) : settings.scenes.length === 0 ? (
        <button type="button" className="scenes-empty" onClick={onOpenControl}>
          <strong>Nenhuma cena</strong>
          <span>Toque para criar a primeira.</span>
        </button>
      ) : (
        <div className="scenes-strip">
          {fixed.map((scene) => {
            const { on, ...props } = tileProps(scene);
            return (
              <button
                key={scene.id}
                type="button"
                {...props}
                aria-label={scene.name}
                aria-pressed={on}
                onClick={() => onApplyScene(scene)}
              >
                {tileFace(scene, on)}
              </button>
            );
          })}
          {slot &&
            (() => {
              const { on, className, ...props } = tileProps(slot);
              return (
                <div ref={slotRef} className={`${className} scene-tile--select`} {...props}>
                  <button
                    type="button"
                    className="scene-tile-apply"
                    aria-label={slot.name}
                    aria-pressed={on}
                    onClick={() => onApplyScene(slot)}
                  >
                    {tileFace(slot, on)}
                  </button>
                  <button
                    type="button"
                    className="scene-tile-more"
                    aria-haspopup="menu"
                    aria-expanded={pickerAnchor !== null}
                    aria-label="Outras cenas"
                    title="Outras cenas"
                    onPointerDown={() => {
                      pickerOpenAtPress.current = pickerAnchor !== null;
                    }}
                    onClick={() => {
                      const wasOpen = pickerOpenAtPress.current;
                      pickerOpenAtPress.current = false;
                      if (wasOpen) return;
                      setPickerAnchor(slotRef.current?.getBoundingClientRect() ?? null);
                    }}
                  >
                    <span>+{overflow.length - 1}</span>
                    <ChevronIcon />
                  </button>
                </div>
              );
            })()}
        </div>
      )}

      {pickerAnchor && (
        <SoundPopover
          anchor={pickerAnchor}
          className="scene-picker"
          label="Outras cenas"
          onClose={() => setPickerAnchor(null)}
        >
          {overflow.map((scene) => {
            const on = scene.id === settings.activeSceneId;
            return (
              <button
                key={scene.id}
                type="button"
                role="menuitemradio"
                aria-checked={on}
                className={["scene-picker-item", on ? "scene-picker-item--active" : ""]
                  .filter(Boolean)
                  .join(" ")}
                style={soundTileStyle(scene.color, scene.color2)}
                title={sceneSummary(scene, state)}
                onClick={() => {
                  setSlotId(scene.id);
                  setPickerAnchor(null);
                  onApplyScene(scene);
                }}
              >
                <span className="sound-tile-name-text">{scene.name}</span>
              </button>
            );
          })}
        </SoundPopover>
      )}
    </div>
  );
});

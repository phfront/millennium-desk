import { useEffect, useState, type ReactNode } from "react";
import {
  CAROUSEL_INTERVAL_OPTIONS,
  nextCarouselGroup,
} from "../../../shared/carousel";

/** Contador que avanca a cada `seconds`; todos os grupos do modulo giram juntos. */
export function useCarouselTick(seconds: number, enabled: boolean) {
  const [tick, setTick] = useState(0);

  useEffect(() => {
    if (!enabled) return;
    const timer = window.setInterval(
      () => setTick((current) => current + 1),
      seconds * 1000,
    );
    return () => window.clearInterval(timer);
  }, [seconds, enabled]);

  return tick;
}

/**
 * Empilha os itens do grupo na mesma linha e mostra um por vez. Todos ficam
 * montados (so o ativo visivel), entao nenhum recarrega ao voltar para a tela.
 */
export function CarouselSlot<T>({
  as: Tag = "div",
  className,
  items,
  tick,
  keyOf,
  render,
}: {
  as?: "div" | "li";
  className?: string;
  items: T[];
  tick: number;
  keyOf: (item: T) => string | number;
  render: (item: T) => ReactNode;
}) {
  const active = tick % items.length;

  return (
    <Tag className={["carousel-slot", className].filter(Boolean).join(" ")}>
      {items.map((item, index) => (
        <div
          key={keyOf(item)}
          className={index === active ? "carousel-item active" : "carousel-item"}
          aria-hidden={index !== active}
        >
          {render(item)}
        </div>
      ))}
      <div className="carousel-dots" aria-hidden="true">
        {items.map((item, index) => (
          <i key={keyOf(item)} className={index === active ? "active" : ""} />
        ))}
      </div>
    </Tag>
  );
}

const groupLabel = (group: number | undefined) =>
  group === undefined ? "Fixo" : `Grupo ${group}`;

/** Botao dos ajustes: cada toque passa o item para o proximo grupo. */
export function CarouselGroupChip({
  name,
  group,
  onChange,
}: {
  name: string;
  group: number | undefined;
  onChange: (group: number | undefined) => void;
}) {
  return (
    <button
      type="button"
      className={
        group === undefined ? "carousel-group-chip" : "carousel-group-chip grouped"
      }
      aria-label={`${name}: ${groupLabel(group)}. Toque para trocar.`}
      title="Fixo ou em um grupo de carrossel"
      onClick={() => onChange(nextCarouselGroup(group))}
    >
      {groupLabel(group)}
    </button>
  );
}

export function CarouselIntervalSetting({
  seconds,
  onChange,
}: {
  seconds: number;
  onChange: (seconds: number) => void;
}) {
  return (
    <div className="segmented">
      {CAROUSEL_INTERVAL_OPTIONS.map((option) => (
        <button
          key={option}
          className={seconds === option ? "selected" : ""}
          onClick={() => onChange(option)}
        >
          {option >= 60 ? `${option / 60} min` : `${option} s`}
        </button>
      ))}
    </div>
  );
}

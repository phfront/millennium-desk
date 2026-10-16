/** Agrupamento em carrossel dos modulos de lista (clima e cotacoes). */

/** Quantos grupos de carrossel cada modulo aceita. */
export const CAROUSEL_MAX_GROUPS = 3;

/** Opcoes de tempo (segundos) em que cada item do grupo fica na tela. */
export const CAROUSEL_INTERVAL_OPTIONS = [3, 5, 10, 15, 30, 60] as const;

export const DEFAULT_CAROUSEL_SECONDS = 10;

/** Grupo valido (1..CAROUSEL_MAX_GROUPS) ou undefined para item fixo. */
export const normalizeCarouselGroup = (value: unknown): number | undefined =>
  typeof value === "number" &&
  Number.isInteger(value) &&
  value >= 1 &&
  value <= CAROUSEL_MAX_GROUPS
    ? value
    : undefined;

export const normalizeCarouselSeconds = (value: unknown): number =>
  typeof value === "number" && Number.isFinite(value)
    ? Math.min(600, Math.max(2, Math.round(value)))
    : DEFAULT_CAROUSEL_SECONDS;

/** Fixo -> Grupo 1 -> ... -> Grupo N -> Fixo. */
export const nextCarouselGroup = (group: number | undefined) =>
  group === undefined
    ? 1
    : group >= CAROUSEL_MAX_GROUPS
      ? undefined
      : group + 1;

export interface CarouselSlot<T> {
  key: string;
  items: T[];
}

/**
 * Monta as linhas do modulo: item fixo ocupa uma linha so dele; os de um
 * mesmo grupo dividem uma linha, na posicao do primeiro item do grupo.
 */
export const buildCarouselSlots = <T>(
  items: T[],
  groupOf: (item: T) => number | undefined,
  keyOf: (item: T) => string | number,
): CarouselSlot<T>[] => {
  const slots: CarouselSlot<T>[] = [];
  const byGroup = new Map<number, CarouselSlot<T>>();
  for (const item of items) {
    const group = normalizeCarouselGroup(groupOf(item));
    if (group === undefined) {
      slots.push({ key: `item-${keyOf(item)}`, items: [item] });
      continue;
    }
    const existing = byGroup.get(group);
    if (existing) {
      existing.items.push(item);
      continue;
    }
    const slot = { key: `group-${group}`, items: [item] };
    byGroup.set(group, slot);
    slots.push(slot);
  }
  return slots;
};

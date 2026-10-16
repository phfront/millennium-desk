import type { ModuleId, ModuleLayout } from "./ModuleCard";

export type SplitDirection = "row" | "column";
export type DropPlacement = "left" | "right" | "top" | "bottom" | "center";

export type LayoutNode =
  | { type: "module"; id: ModuleId }
  | { type: "stack"; modules: ModuleId[]; activeId: ModuleId }
  | {
      type: "split";
      direction: SplitDirection;
      ratio: number;
      first: LayoutNode;
      second: LayoutNode;
    };

export interface LayoutRect {
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface LayoutDivider {
  path: string;
  direction: SplitDirection;
  parent: LayoutRect;
  position: number;
}

const normalizeLegacyModuleId = (id: string): ModuleId | null => {
  if (id === "spotify") return "media";
  if (id === "youtube") return null;
  return [
    "tasks",
    "weather",
    "media",
    "system",
    "shortcuts",
    "quotes",
    "shello",
    "soundboard",
    "scenes",
  ].includes(id)
    ? (id as ModuleId)
    : null;
};

export const migrateLegacyLayoutModules = (
  node: LayoutNode | null,
): LayoutNode | null => {
  if (!node) return null;
  if (node.type === "module") {
    const id = normalizeLegacyModuleId(node.id);
    return id ? { type: "module", id } : null;
  }
  if (node.type === "stack") {
    const modules = [
      ...new Set(node.modules.map(normalizeLegacyModuleId).filter(Boolean)),
    ] as ModuleId[];
    if (modules.length === 0) return null;
    if (modules.length === 1) return { type: "module", id: modules[0] };
    const activeId = normalizeLegacyModuleId(node.activeId);
    return {
      type: "stack",
      modules,
      activeId: activeId && modules.includes(activeId) ? activeId : modules[0],
    };
  }
  const first = migrateLegacyLayoutModules(node.first);
  const second = migrateLegacyLayoutModules(node.second);
  if (!first) return second;
  if (!second) return first;
  return { ...node, first, second };
};

export const collectModulesInLayout = (node: LayoutNode | null): ModuleId[] => {
  if (!node) return [];
  if (node.type === "module") return [node.id];
  if (node.type === "stack") return node.modules;
  return [
    ...collectModulesInLayout(node.first),
    ...collectModulesInLayout(node.second),
  ];
};

/** Limites proporcionais ao arrastar divisores da grid. */
export const GRID_MIN_ROW_RATIO = 0.1;
export const GRID_MIN_COLUMN_RATIO = 0.1;
export const GRID_MIN_VIEWPORT_HEIGHT = 480;
export const WEATHER_LAYOUT_MAX_RATIO = 0.45;

export const createInitialLayoutTree = (): LayoutNode => ({
  type: "split",
  direction: "row",
  ratio: 0.3,
  first: { type: "module", id: "tasks" },
  second: {
    type: "split",
    direction: "column",
    ratio: WEATHER_LAYOUT_MAX_RATIO,
    first: { type: "module", id: "weather" },
    second: {
      type: "split",
      direction: "row",
      ratio: 0.24,
      first: { type: "module", id: "system" },
      second: { type: "module", id: "media" },
    },
  },
});

const minRatio = (direction: SplitDirection) =>
  direction === "column" ? GRID_MIN_COLUMN_RATIO : GRID_MIN_ROW_RATIO;

/** A borda do no que encosta no divisor arrastado: o fim do primeiro lado, o comeco do segundo. */
type DragEdge = "start" | "end";

/**
 * O menor tamanho que o no aceita ao encolher pela borda `edge`, no eixo `direction`. So o modulo
 * encostado no divisor encolhe (ate o limite proporcional ao vizinho dele); o resto fica como esta.
 */
const minSizeAlong = (
  node: LayoutNode,
  direction: SplitDirection,
  size: number,
  edge: DragEdge,
): number => {
  if (node.type !== "split") return 0;
  if (node.direction !== direction) {
    return Math.max(
      minSizeAlong(node.first, direction, size, edge),
      minSizeAlong(node.second, direction, size, edge),
    );
  }
  const firstSize = size * node.ratio;
  const secondSize = size - firstSize;
  const kept = edge === "end" ? firstSize : secondSize;
  const moving = edge === "end" ? node.second : node.first;
  const movingSize = edge === "end" ? secondSize : firstSize;
  const minimum = minRatio(direction);
  // Um lado que ja esta abaixo do limite nao e forcado a crescer
  const floor = Math.min(movingSize, (kept * minimum) / (1 - minimum));
  return kept + Math.max(floor, minSizeAlong(moving, direction, movingSize, edge));
};

/**
 * Muda o tamanho do no de `size` para `nextSize` mexendo so no que encosta na borda `edge`: os
 * outros modulos da mesma fileira mantem o tamanho que tinham.
 */
const resizeAlong = (
  node: LayoutNode,
  direction: SplitDirection,
  size: number,
  nextSize: number,
  edge: DragEdge,
): LayoutNode => {
  if (node.type !== "split" || size === nextSize) return node;
  if (node.direction !== direction) {
    return {
      ...node,
      first: resizeAlong(node.first, direction, size, nextSize, edge),
      second: resizeAlong(node.second, direction, size, nextSize, edge),
    };
  }
  const firstSize = size * node.ratio;
  const secondSize = size - firstSize;
  if (edge === "end") {
    return {
      ...node,
      ratio: firstSize / nextSize,
      second: resizeAlong(node.second, direction, secondSize, nextSize - firstSize, edge),
    };
  }
  const nextFirst = nextSize - secondSize;
  return {
    ...node,
    ratio: nextFirst / nextSize,
    first: resizeAlong(node.first, direction, firstSize, nextFirst, edge),
  };
};

export const calculateLayout = (
  node: LayoutNode | null,
  bounds: LayoutRect,
  path = "root",
): { modules: ModuleLayout[]; dividers: LayoutDivider[] } => {
  if (!node) return { modules: [], dividers: [] };
  if (node.type === "module") {
    return {
      modules: [
        {
          id: node.id,
          moduleIds: [node.id],
          layoutKey: node.id,
          ...bounds,
        },
      ],
      dividers: [],
    };
  }
  if (node.type === "stack") {
    return {
      modules: [
        {
          id: node.activeId,
          moduleIds: node.modules,
          layoutKey: `stack:${node.modules.join("|")}`,
          ...bounds,
        },
      ],
      dividers: [],
    };
  }

  const firstSize =
    node.direction === "row"
      ? bounds.width * node.ratio
      : bounds.height * node.ratio;
  const firstBounds: LayoutRect =
    node.direction === "row"
      ? { ...bounds, width: firstSize }
      : { ...bounds, height: firstSize };
  const secondBounds: LayoutRect =
    node.direction === "row"
      ? {
          x: bounds.x + firstSize,
          y: bounds.y,
          width: bounds.width - firstSize,
          height: bounds.height,
        }
      : {
          x: bounds.x,
          y: bounds.y + firstSize,
          width: bounds.width,
          height: bounds.height - firstSize,
        };
  const first = calculateLayout(node.first, firstBounds, `${path}.first`);
  const second = calculateLayout(node.second, secondBounds, `${path}.second`);

  return {
    modules: [...first.modules, ...second.modules],
    dividers: [
      ...first.dividers,
      ...second.dividers,
      {
        path,
        direction: node.direction,
        parent: bounds,
        position:
          node.direction === "row"
            ? bounds.x + firstSize
            : bounds.y + firstSize,
      },
    ],
  };
};

export const removeModule = (
  node: LayoutNode | null,
  id: ModuleId,
): LayoutNode | null => {
  if (!node) return null;
  if (node.type === "module") return node.id === id ? null : node;
  if (node.type === "stack") {
    if (!node.modules.includes(id)) return node;
    const modules = node.modules.filter((moduleId) => moduleId !== id);
    if (modules.length === 0) return null;
    if (modules.length === 1) return { type: "module", id: modules[0] };
    return {
      ...node,
      modules,
      activeId: modules.includes(node.activeId) ? node.activeId : modules[0],
    };
  }

  const first = removeModule(node.first, id);
  const second = removeModule(node.second, id);
  if (!first) return second;
  if (!second) return first;
  return { ...node, first, second };
};

const insertAtTarget = (
  node: LayoutNode,
  source: ModuleId,
  target: ModuleId,
  placement: DropPlacement,
): LayoutNode => {
  if (node.type !== "split") {
    const targetModules =
      node.type === "module" ? [node.id] : node.modules;
    if (!targetModules.includes(target)) return node;
    if (placement === "center") {
      return {
        type: "stack",
        modules: [...targetModules, source],
        activeId: source,
      };
    }
    const incoming: LayoutNode = { type: "module", id: source };
    const direction: SplitDirection =
      placement === "left" || placement === "right" ? "row" : "column";
    const incomingFirst = placement === "left" || placement === "top";
    return {
      type: "split",
      direction,
      ratio: 0.5,
      first: incomingFirst ? incoming : node,
      second: incomingFirst ? node : incoming,
    };
  }
  return {
    ...node,
    first: insertAtTarget(node.first, source, target, placement),
    second: insertAtTarget(node.second, source, target, placement),
  };
};

export const placeModule = (
  root: LayoutNode,
  source: ModuleId,
  target: ModuleId,
  placement: DropPlacement,
): LayoutNode => {
  const withoutSource = removeModule(root, source);
  if (!withoutSource) return root;
  return insertAtTarget(withoutSource, source, target, placement);
};

export const appendModule = (
  root: LayoutNode | null,
  id: ModuleId,
): LayoutNode => {
  const incoming: LayoutNode = { type: "module", id };
  if (!root) return incoming;
  return {
    type: "split",
    direction: "row",
    ratio: 0.7,
    first: root,
    second: incoming,
  };
};

export const activateStackModule = (
  node: LayoutNode,
  id: ModuleId,
): LayoutNode => {
  if (node.type === "module") return node;
  if (node.type === "stack") {
    return node.modules.includes(id) ? { ...node, activeId: id } : node;
  }
  return {
    ...node,
    first: activateStackModule(node.first, id),
    second: activateStackModule(node.second, id),
  };
};

/** Retira um modulo de um grupo e divide o espaco atual entre os dois. */
export const detachStackModule = (
  node: LayoutNode,
  id: ModuleId,
): LayoutNode => {
  if (node.type === "module") return node;
  if (node.type === "stack") {
    if (!node.modules.includes(id) || node.modules.length < 2) return node;
    const remaining = node.modules.filter((moduleId) => moduleId !== id);
    const grouped: LayoutNode =
      remaining.length === 1
        ? { type: "module", id: remaining[0] }
        : {
            type: "stack",
            modules: remaining,
            activeId: remaining.includes(node.activeId)
              ? node.activeId
              : remaining[0],
          };
    return {
      type: "split",
      direction: "row",
      ratio: 0.5,
      first: grouped,
      second: { type: "module", id },
    };
  }
  return {
    ...node,
    first: detachStackModule(node.first, id),
    second: detachStackModule(node.second, id),
  };
};

/**
 * Arrasta o divisor de um split. So os dois modulos encostados no divisor mudam de tamanho: os
 * splits de dentro, no mesmo eixo, sao recalculados para o resto ficar onde estava.
 */
export const updateSplitRatio = (
  node: LayoutNode,
  path: string,
  ratio: number,
  currentPath = "root",
): LayoutNode => {
  if (node.type !== "split") return node;
  if (currentPath === path) {
    const { direction } = node;
    const minimum = minRatio(direction);
    // Tamanhos em fracao deste split: o primeiro lado vai de node.ratio para next
    const low = Math.max(
      Math.min(minimum, node.ratio),
      minSizeAlong(node.first, direction, node.ratio, "end"),
    );
    const high = Math.min(
      Math.max(1 - minimum, node.ratio),
      1 - minSizeAlong(node.second, direction, 1 - node.ratio, "start"),
    );
    const next = Math.min(high, Math.max(low, ratio));
    return {
      ...node,
      ratio: next,
      first: resizeAlong(node.first, direction, node.ratio, next, "end"),
      second: resizeAlong(node.second, direction, 1 - node.ratio, 1 - next, "start"),
    };
  }
  return {
    ...node,
    first: updateSplitRatio(node.first, path, ratio, `${currentPath}.first`),
    second: updateSplitRatio(node.second, path, ratio, `${currentPath}.second`),
  };
};

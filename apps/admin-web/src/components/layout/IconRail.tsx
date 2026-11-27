
import {
  PanelLeftClose,
  PanelLeftOpen,
} from "lucide-react";

import {
  navigationItems,
  type PageId,
} from "../../data/navigation";

type IconRailProps = {
  activePage: PageId;
  expanded: boolean;
  onSelect: (page: PageId) => void;
  onToggle: () => void;
};

export default function IconRail({
  activePage,
  expanded,
  onSelect,
  onToggle,
}: IconRailProps) {
  return (
    <aside className="sticky top-[76px] hidden h-[calc(100vh-76px)] w-[76px] shrink-0 flex-col items-center border-r border-cyan-900/30 bg-[#091524] py-5 lg:flex">

      <nav
        aria-label="Quick navigation"
        className="flex w-full flex-1 flex-col items-center gap-2 overflow-y-auto"
      >
        {navigationItems.map((item) => {
          const Icon = item.icon;
          const selected = activePage === item.id;

          return (
            <button
              key={item.id}
              type="button"
              title={item.label}
              aria-label={item.label}
              aria-current={selected ? "page" : undefined}
              onClick={() => onSelect(item.id)}
              className={`
                flex h-12 w-12 cursor-pointer
                items-center justify-center
                rounded-2xl border
                transition-all duration-200
                ${
                  selected
                    ? "border-cyan-400/60 bg-cyan-400/15 text-cyan-300 shadow-[0_0_20px_rgba(34,211,238,0.18)]"
                    : "border-transparent text-slate-400 hover:bg-white/10 hover:text-white"
                }
              `}
            >
              <Icon size={21} />
            </button>
          );
        })}
      </nav>

      <button
        type="button"
        onClick={onToggle}
        aria-label={
          expanded
            ? "Collapse navigation"
            : "Expand navigation"
        }
        title={
          expanded
            ? "Collapse navigation"
            : "Expand navigation"
        }
        className="mt-4 flex h-12 w-12 cursor-pointer items-center justify-center rounded-xl text-slate-400 transition-colors hover:bg-white/10 hover:text-cyan-300"
      >
        {expanded ? (
          <PanelLeftClose size={21} />
        ) : (
          <PanelLeftOpen size={21} />
        )}
      </button>

    </aside>
  );
}

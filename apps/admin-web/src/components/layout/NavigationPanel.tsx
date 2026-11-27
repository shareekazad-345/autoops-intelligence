
import {
  PanelLeftClose,
  Settings,
} from "lucide-react";

import {
  navigationItems,
  type PageId,
} from "../../data/navigation";

type NavigationPanelProps = {
  activePage: PageId;
  onSelect: (page: PageId) => void;
  onClose: () => void;
};

const groups = ["Workspace", "Operations"] as const;

export default function NavigationPanel({
  activePage,
  onSelect,
  onClose,
}: NavigationPanelProps) {
  return (
    <aside className="flex h-full min-h-0 flex-col overflow-hidden rounded-3xl border border-cyan-800/40 bg-gradient-to-b from-[#15293D] to-[#0B1A2B] shadow-2xl">

      {/* Navigation Header */}
      <div className="flex shrink-0 items-center justify-between px-5 py-4">
        <div>
          <h2 className="font-semibold text-white">
            Navigation
          </h2>
          <p className="mt-1 text-xs text-slate-400">
            Service management
          </p>
        </div>

        <button
          type="button"
          onClick={onClose}
          aria-label="Collapse navigation"
          className="cursor-pointer rounded-lg p-2 text-slate-400 transition-colors hover:bg-white/10 hover:text-white"
        >
          <PanelLeftClose size={19} />
        </button>
      </div>

      {/* Main Navigation */}
      <nav
        aria-label="Main navigation"
        className="autoops-nav-scroll min-h-0 flex-1 space-y-4 overflow-y-auto px-3 py-2"
      >
        {groups.map((group) => (
          <div key={group}>
            <p className="mb-2 px-3 text-[10px] font-semibold uppercase tracking-[0.2em] text-slate-500">
              {group}
            </p>

            <div className="space-y-1">
              {navigationItems
                .filter((item) => item.group === group)
                .map((item) => {
                  const Icon = item.icon;
                  const selected = activePage === item.id;

                  return (
                    <button
                      key={item.id}
                      type="button"
                      onClick={() => onSelect(item.id)}
                      aria-current={
                        selected ? "page" : undefined
                      }
                      className={`
                        flex w-full cursor-pointer items-center
                        gap-3 rounded-xl px-4 py-2.5
                        text-left text-sm transition-all
                        ${
                          selected
                            ? "bg-gradient-to-r from-cyan-500/25 to-cyan-500/5 font-medium text-cyan-300 ring-1 ring-cyan-500/30"
                            : "text-slate-300 hover:bg-white/5 hover:text-white"
                        }
                      `}
                    >
                      <Icon size={19} className="shrink-0" />
                      <span>{item.label}</span>
                    </button>
                  );
                })}
            </div>
          </div>
        ))}
      </nav>

      {/* Bottom Section */}
      <div className="shrink-0 border-t border-white/5 p-3">

        {/* Settings */}
        <button
          type="button"
          onClick={() => onSelect("settings")}
          aria-current={
            activePage === "settings" ? "page" : undefined
          }
          className={`flex w-full cursor-pointer items-center gap-3 rounded-xl px-4 py-2.5 text-sm transition-colors ${
            activePage === "settings"
              ? "bg-cyan-500/15 text-cyan-300"
              : "text-slate-300 hover:bg-white/5 hover:text-white"
          }`}
        >
          <Settings size={19} />
          Settings
        </button>

        {/* Compact Brand Card */}
        <div className="mt-3 rounded-xl border border-cyan-500/20 bg-cyan-500/5 p-3">
          <p className="text-[11px] font-semibold text-cyan-300">
            AUTOOPS INTELLIGENCE
          </p>

          <p className="mt-1 text-[11px] leading-5 text-slate-400">
            Smarter inspections. Faster repairs.
          </p>
        </div>
      </div>
    </aside>
  );
}

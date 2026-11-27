
import { useState } from "react";
import { CarFront, Menu, Search } from "lucide-react";

import {
  navigationItems,
  type PageId,
} from "../../data/navigation";

type TopBarProps = {
  onMenuOpen: () => void;
  onSelect: (page: PageId) => void;
};

export default function TopBar({
  onMenuOpen,
  onSelect,
}: TopBarProps) {
  const [search, setSearch] = useState("");
  const [focused, setFocused] = useState(false);

  const results = navigationItems.filter((item) =>
    item.label.toLowerCase().includes(search.toLowerCase())
  );

  function selectResult(page: PageId) {
    onSelect(page);
    setSearch("");
    setFocused(false);
  }

  return (
    <header className="sticky top-0 z-30 flex h-[76px] items-center justify-between gap-5 border-b border-cyan-900/30 bg-[#091524]/95 px-5 backdrop-blur-xl lg:px-7">

      {/* Brand */}
      <div className="flex shrink-0 items-center gap-3">
        <button
          type="button"
          onClick={onMenuOpen}
          aria-label="Open navigation menu"
          className="cursor-pointer rounded-lg p-2 text-slate-300 hover:bg-white/10 lg:hidden"
        >
          <Menu size={23} />
        </button>

        <CarFront className="h-9 w-9 text-cyan-400" />

        <div>
          <h1 className="text-lg font-bold tracking-tight text-white">
            AUTOOPS
          </h1>
          <p className="text-[9px] tracking-[0.3em] text-cyan-300">
            INTELLIGENCE
          </p>
        </div>
      </div>

      {/* Workspace search */}
      <div
        className="relative hidden w-full max-w-sm sm:block"
        onBlur={(event) => {
          if (!event.currentTarget.contains(event.relatedTarget)) {
            setFocused(false);
          }
        }}
      >
        <Search
          size={18}
          className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-slate-400"
        />

        <input
          type="search"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onFocus={() => setFocused(true)}
          onKeyDown={(event) => {
            if (event.key === "Escape") {
              setFocused(false);
            }

            if (event.key === "Enter" && results.length > 0) {
              selectResult(results[0].id);
            }
          }}
          placeholder="Search workspaces..."
          aria-label="Search workspaces"
          className="w-full rounded-2xl border border-white/10 bg-[#172B40] py-3 pl-11 pr-4 text-sm text-white outline-none transition-colors placeholder:text-slate-400 focus:border-cyan-400/50"
        />

        {focused && search.trim().length > 0 && (
          <div className="absolute left-0 right-0 top-full z-50 mt-2 overflow-hidden rounded-xl border border-cyan-900/50 bg-[#142338] p-2 shadow-2xl">
            {results.length > 0 ? (
              results.map((item) => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => selectResult(item.id)}
                  className="block w-full cursor-pointer rounded-lg px-4 py-3 text-left text-sm text-slate-200 hover:bg-cyan-400/10 hover:text-cyan-300"
                >
                  {item.label}
                </button>
              ))
            ) : (
              <p className="p-3 text-sm text-slate-400">
                No matching workspaces
              </p>
            )}
          </div>
        )}
      </div>

      {/* Demo user */}
      <div className="flex shrink-0 items-center gap-3">
        <div className="flex h-10 w-10 items-center justify-center rounded-full border border-cyan-500/30 bg-cyan-500/15 text-sm font-semibold text-cyan-300">
          SM
        </div>

        <div className="hidden xl:block">
          <p className="text-sm font-medium text-white">
            Service Manager
          </p>
          <p className="text-xs text-slate-400">
            Demo workspace
          </p>
        </div>
      </div>
    </header>
  );
}

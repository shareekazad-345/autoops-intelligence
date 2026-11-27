
import { useState, type ReactNode } from "react";

import IconRail from "./IconRail";
import NavigationPanel from "./NavigationPanel";
import TopBar from "./TopBar";

import type { PageId } from "../../data/navigation";

type AppLayoutProps = {
  activePage: PageId;
  onSelect: (page: PageId) => void;
  children: ReactNode;
};

export default function AppLayout({
  activePage,
  onSelect,
  children,
}: AppLayoutProps) {
  const [expanded, setExpanded] = useState(true);
  const [mobileOpen, setMobileOpen] = useState(false);

  function handleSelect(page: PageId) {
    onSelect(page);
    setMobileOpen(false);
  }

  return (
    <div className="min-h-screen bg-auto-bg text-white">
      <TopBar
        onMenuOpen={() => setMobileOpen(true)}
        onSelect={handleSelect}
      />

      <div className="flex min-h-[calc(100vh-76px)]">

        {/* Floating icon navigation */}
        <IconRail
          activePage={activePage}
          expanded={expanded}
          onSelect={handleSelect}
          onToggle={() => setExpanded(!expanded)}
        />

        {/* Expandable desktop navigation */}
        {expanded && (
          <aside className="hidden w-[265px] shrink-0 p-4 pr-0 lg:block">
            <div className="sticky top-[92px] h-[calc(100vh-108px)]">
              <NavigationPanel
                activePage={activePage}
                onSelect={handleSelect}
                onClose={() => setExpanded(false)}
              />
            </div>
          </aside>
        )}

        {/* Current workspace */}
        <main className="min-w-0 flex-1 px-5 py-8 sm:px-7 xl:px-10">
          {children}
        </main>
      </div>

      {/* Mobile navigation drawer */}
      {mobileOpen && (
        <div
          className="fixed inset-0 z-50 bg-black/70 backdrop-blur-sm lg:hidden"
          onClick={() => setMobileOpen(false)}
        >
          <div
            className="h-full w-[min(85vw,310px)] p-3"
            onClick={(event) => event.stopPropagation()}
          >
            <NavigationPanel
              activePage={activePage}
              onSelect={handleSelect}
              onClose={() => setMobileOpen(false)}
            />
          </div>
        </div>
      )}
    </div>
  );
}


import React, { useState } from "react";
import ReactDOM from "react-dom/client";

import {
  Bot,
  CalendarDays,
  Camera,
  CarFront,
  Sparkles,
  Wrench,
} from "lucide-react";

import WorkshopDashboard from "./pages/WorkshopDashboard";

import WorkshopAgent4Panel from
  "./components/WorkshopAgent4Panel";

import RentalDashboard from "./pages/RentalDashboard";

import VerifiedHandoverDashboard from
  "./pages/VerifiedHandoverDashboard";

import "./index.css";

// ============================================
// AUTOOPS INTELLIGENCE
// WORKSHOP & RENTAL WORKSPACE
// ============================================

type WorkspaceTab =
  | "workshop"
  | "agent4"
  | "rentals"
  | "handover";

function WorkshopWorkspace() {
  const [activeTab, setActiveTab] =
    useState<WorkspaceTab>("workshop");

  function switchTab(nextTab: WorkspaceTab) {
    setActiveTab(nextTab);

    window.scrollTo({
      top: 0,
      behavior: "smooth",
    });
  }

  function tabStyle(tab: WorkspaceTab): string {
    return (
      "inline-flex items-center gap-2 " +
      "rounded-lg px-4 py-2.5 " +
      "text-sm font-semibold transition " +
      (activeTab === tab
        ? "bg-cyan-400 text-[#071827]"
        : "text-slate-300 hover:bg-white/5")
    );
  }

  return (
    <div className="min-h-screen bg-[#0B1625]">

      {/* WORKSPACE NAVIGATION */}

      <nav className="sticky top-0 z-40 border-b border-cyan-400/20 bg-[#081827]/95 px-4 py-3 backdrop-blur-xl md:px-8">
        <div className="mx-auto flex max-w-[1440px] flex-wrap items-center justify-between gap-4">

          {/* PLATFORM BRAND */}

          <div className="flex items-center gap-3 text-white">
            <div className="rounded-xl bg-cyan-400/10 p-2.5">
              <Wrench
                size={20}
                className="text-cyan-300"
              />
            </div>

            <div>
              <p className="text-sm font-bold">
                AutoOps Intelligence
              </p>

              <p className="text-xs text-slate-400">
                Automotive Operations Platform
              </p>
            </div>
          </div>

          {/* WORKSPACE TABS */}

          <div className="flex flex-wrap items-center gap-2 rounded-xl border border-slate-700 bg-[#0B1E30] p-1.5">

            <button
              type="button"
              onClick={() => switchTab("workshop")}
              className={tabStyle("workshop")}
            >
              <CalendarDays size={17} />
              Workshop
            </button>

            <button
              type="button"
              onClick={() => switchTab("agent4")}
              className={tabStyle("agent4")}
            >
              <Sparkles size={17} />
              Smart Scheduling
              <Bot size={16} />
            </button>

            <button
              type="button"
              onClick={() => switchTab("rentals")}
              className={tabStyle("rentals")}
            >
              <CarFront size={18} />
              Vehicle Rentals
            </button>

            <button
              type="button"
              onClick={() => switchTab("handover")}
              className={tabStyle("handover")}
            >
              <Camera size={18} />
              Vehicle Handover
            </button>
          </div>
        </div>
      </nav>

      {/* ACTIVE WORKSPACE */}

      {activeTab === "workshop" ? (
        <WorkshopDashboard />
      ) : activeTab === "agent4" ? (
        <WorkshopAgent4Panel
          onViewWorkshop={() =>
            switchTab("workshop")
          }
        />
      ) : activeTab === "rentals" ? (
        <RentalDashboard />
      ) : (
        <VerifiedHandoverDashboard />
      )}
    </div>
  );
}

ReactDOM.createRoot(
  document.getElementById("workshop-root")!
).render(
  <React.StrictMode>
    <WorkshopWorkspace />
  </React.StrictMode>
);

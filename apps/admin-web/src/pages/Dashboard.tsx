
import {
  ClipboardCheck,
  BrainCircuit,
  Wrench,
  ShieldAlert,
  ArrowRight,
} from "lucide-react";

import type { PageId } from "../data/navigation";

type DashboardProps = {
  onNavigate: (page: PageId) => void;
};

const metrics = [
  {
    label: "Inspections",
    value: "128",
    icon: ClipboardCheck,
    page: "reports" as PageId,
  },
  {
    label: "AI Reviews",
    value: "24",
    icon: BrainCircuit,
    page: "ai-reviews" as PageId,
  },
  {
    label: "Active Repairs",
    value: "18",
    icon: Wrench,
    page: "work-orders" as PageId,
  },
];

export default function Dashboard({
  onNavigate,
}: DashboardProps) {
  return (
    <div className="mx-auto max-w-[1500px]">

      {/* Page heading */}
      <div className="mb-8">
        <p className="text-xs font-semibold uppercase tracking-[0.2em] text-cyan-400">
          Operations Center
        </p>

        <h1 className="mt-3 text-3xl font-bold tracking-tight sm:text-4xl">
          Dashboard Overview
        </h1>

        <p className="mt-2 text-sm text-slate-400">
          Vehicle inspections, AI assessments, and repair
          operations at a glance.
        </p>
      </div>

      {/* KPI cards */}
      <section className="grid gap-5 md:grid-cols-3">
        {metrics.map((metric) => {
          const Icon = metric.icon;

          return (
            <button
              key={metric.label}
              type="button"
              onClick={() => onNavigate(metric.page)}
              className="group cursor-pointer rounded-3xl border border-cyan-900/40 bg-gradient-to-br from-[#1E3044] to-[#101E30] p-6 text-left shadow-xl transition-all duration-300 hover:-translate-y-1 hover:border-cyan-400/40 hover:shadow-[0_15px_45px_rgba(34,211,238,0.08)]"
            >
              <div className="flex items-center gap-5">
                <div className="rounded-2xl bg-cyan-400/10 p-4 transition-colors group-hover:bg-cyan-400/20">
                  <Icon className="h-7 w-7 text-cyan-400" />
                </div>

                <div>
                  <p className="text-sm text-slate-400">
                    {metric.label}
                  </p>
                  <h2 className="mt-1 text-4xl font-bold">
                    {metric.value}
                  </h2>
                </div>
              </div>
            </button>
          );
        })}
      </section>

      {/* Vehicle Inspection Overview */}
      <section className="mt-7 overflow-hidden rounded-3xl border border-cyan-900/50 bg-gradient-to-br from-[#172B40] to-[#0D1C2D] p-6 shadow-2xl lg:p-8">

        <div className="mb-7 flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-xl font-semibold sm:text-2xl">
            Vehicle Inspection Overview
          </h2>

          <button
            type="button"
            onClick={() => onNavigate("reports")}
            className="inline-flex cursor-pointer items-center gap-2 text-sm text-slate-300 hover:text-cyan-300"
          >
            View Reports
            <ArrowRight size={17} />
          </button>
        </div>

        <div className="grid gap-8 xl:grid-cols-2 xl:items-center">

          {/* Vehicle photograph */}
          <div className="group relative min-h-[260px] overflow-hidden rounded-2xl border border-cyan-900/30 bg-[#101E30] sm:min-h-[350px]">
            <img
              src="/images/vehicle-hero.jpg"
              alt="Demo vehicle inspection preview"
              className="absolute inset-0 h-full w-full object-cover object-center transition-transform duration-700 group-hover:scale-105"
            />

            <div className="absolute inset-0 bg-gradient-to-t from-[#071422]/80 via-transparent to-transparent" />

            <div className="absolute bottom-5 left-5 right-5">
              <span className="inline-flex rounded-full border border-cyan-400/30 bg-[#0B1625]/80 px-4 py-2 text-xs font-medium text-cyan-300 backdrop-blur-md">
                Vehicle Inspection · Demo Preview
              </span>
            </div>
          </div>

          {/* Inspection details */}
          <div className="space-y-6 xl:border-l xl:border-white/10 xl:pl-8">
            <div>
              <p className="mb-2 text-xs font-medium uppercase tracking-[0.18em] text-cyan-400">
                Latest Inspection Report
              </p>

              <h3 className="text-2xl font-bold sm:text-3xl">
                Report #DR-1042
              </h3>

              <p className="mt-3 text-slate-400">
                Front bumper inspection
              </p>
            </div>

            <div className="flex items-center gap-3 rounded-xl border border-amber-500/30 bg-amber-500/10 px-5 py-4 text-amber-400">
              <ShieldAlert className="h-6 w-6 shrink-0" />

              <span className="font-semibold">
                Human review required
              </span>
            </div>

            <p className="text-sm text-slate-400">
              Awaiting service advisor
            </p>

            <button
              type="button"
              onClick={() => onNavigate("ai-reviews")}
              className="inline-flex cursor-pointer items-center gap-3 rounded-full border border-cyan-400/40 bg-cyan-400/5 px-5 py-3 text-sm font-medium transition-colors hover:bg-cyan-400/15"
            >
              <span className="h-2.5 w-2.5 rounded-full bg-cyan-400" />
              View AI Workflow
              <ArrowRight size={16} />
            </button>
          </div>
        </div>
      </section>

      <p className="mt-5 text-xs text-slate-500">
        AutoOps Intelligence · Sample dashboard data
      </p>
    </div>
  );
}

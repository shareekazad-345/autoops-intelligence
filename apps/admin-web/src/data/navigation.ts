
import {
  LayoutDashboard,
  ClipboardList,
  BrainCircuit,
  FileText,
  Wrench,
  Users,
  BarChart3,
  CalendarDays,
  Settings,
  type LucideIcon,
} from "lucide-react";

export type PageId =
  | "dashboard"
  | "reports"
  | "ai-reviews"
  | "work-orders"
  | "estimates"
  | "customers"
  | "analytics"
  | "appointments"
  | "settings";

export type NavigationItem = {
  id: PageId;
  label: string;
  icon: LucideIcon;
  group: "Workspace" | "Operations" | "System";
};

export const navigationItems: NavigationItem[] = [
  {
    id: "dashboard",
    label: "Dashboard",
    icon: LayoutDashboard,
    group: "Workspace",
  },
  {
    id: "reports",
    label: "Damage Reports",
    icon: ClipboardList,
    group: "Workspace",
  },
  {
    id: "ai-reviews",
    label: "AI Reviews",
    icon: BrainCircuit,
    group: "Workspace",
  },
  {
    id: "work-orders",
    label: "Repair Orders",
    icon: Wrench,
    group: "Workspace",
  },
  {
    id: "estimates",
    label: "Estimates",
    icon: FileText,
    group: "Workspace",
  },
  {
    id: "customers",
    label: "Customers",
    icon: Users,
    group: "Operations",
  },
  {
    id: "analytics",
    label: "Analytics",
    icon: BarChart3,
    group: "Operations",
  },
  {
    id: "appointments",
    label: "Appointments",
    icon: CalendarDays,
    group: "Operations",
  },
  {
    id: "settings",
    label: "Settings",
    icon: Settings,
    group: "System",
  },
];

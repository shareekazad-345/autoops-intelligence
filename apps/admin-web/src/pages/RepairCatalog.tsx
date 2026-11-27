
import {
  useEffect,
  useMemo,
  useState,
  type FormEvent,
} from "react";

import {
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  Clock3,
  FileCheck2,
  History,
  Package,
  Plus,
  RefreshCw,
  Search,
  ShieldAlert,
  ShieldCheck,
  Wrench,
  X,
} from "lucide-react";

import MultiAgentWorkflowPanel from "../components/MultiAgentWorkflowPanel";

import RepairEstimatorPanel from "../components/RepairEstimatorPanel";

// ============================================
// 1. TYPES
// ============================================

type CatalogKind = "Part" | "Labor";

type VerificationAction = "Verified" | "Revoked";

type CatalogItem = {
  id: string;
  code: string;
  name: string;
  description: string;
  kind: CatalogKind;
  unitOfMeasure: string;
  unitPrice: number;
  currencyCode: string;
  priceSource: string | null;
  priceVerifiedAtUtc: string | null;
  isActive: boolean;
};

type VerificationRecord = {
  id: string;
  action: VerificationAction;
  performedByUserId: string;
  evidenceReference: string;
  notes: string;
  unitPriceSnapshot: number;
  currencyCodeSnapshot: string;
  priceSourceSnapshot: string | null;
  createdAtUtc: string;
};

type VerificationHistory = {
  catalogItemId: string;
  catalogCode: string;
  isVerified: boolean;
  priceVerifiedAtUtc: string | null;
  records: VerificationRecord[];
};

// ============================================
// 2. STYLING
// ============================================

const panel =
  "rounded-2xl border border-cyan-400/15 bg-[#10253A]";

const field =
  "w-full rounded-xl border border-slate-600 bg-[#091A2B] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400 disabled:opacity-50";

// ============================================
// 3. API ERROR HELPER
// ============================================

async function readError(
  response: Response
): Promise<string> {
  try {
    const value: unknown = await response.json();

    if (
      value &&
      typeof value === "object" &&
      "message" in value
    ) {
      const message = (
        value as { message?: unknown }
      ).message;

      if (typeof message === "string") {
        return message;
      }
    }
  } catch {
    // Failed HTTP responses may have empty bodies.
  }

  return `Request failed: HTTP ${response.status}`;
}

// ============================================
// 4. DEMO PRICE DETECTION
// ============================================

function isDemo(item: CatalogItem): boolean {
  const code = item.code.trim().toUpperCase();

  const source = (item.priceSource ?? "")
    .trim()
    .toUpperCase();

  return (
    code.startsWith("DEMO-") ||
    source.startsWith("DEMO") ||
    source === "DEVELOPMENT TEST DATA"
  );
}

// ============================================
// 5. MONEY DISPLAY
// ============================================

function priceLabel(
  currency: string,
  amount: number
): string {
  return `${currency} ${Number(amount).toLocaleString(
    "en-LK",
    {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }
  )}`;
}

// ============================================
// 6. REPAIR CATALOG PAGE
// ============================================

export default function RepairCatalog() {

  // ========================================
  // CATALOG STATE
  // ========================================

  const [items, setItems] =
    useState<CatalogItem[]>([]);

  const [loading, setLoading] =
    useState(true);

  const [reloadKey, setReloadKey] =
    useState(0);

  const [search, setSearch] =
    useState("");

  const [filter, setFilter] =
    useState<"All" | CatalogKind>("All");

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  // ========================================
  // NEW CATALOG ITEM STATE
  // ========================================

  const [showForm, setShowForm] =
    useState(false);

  const [saving, setSaving] =
    useState(false);

  const [createError, setCreateError] =
    useState<string | null>(null);

  const [code, setCode] =
    useState("");

  const [name, setName] =
    useState("");

  const [description, setDescription] =
    useState("");

  const [kind, setKind] =
    useState<CatalogKind>("Part");

  const [price, setPrice] =
    useState("");

  const [currency, setCurrency] =
    useState("LKR");

  const [source, setSource] =
    useState("");

  const [demo, setDemo] =
    useState(true);

  // ========================================
  // PRICE VERIFICATION STATE
  // ========================================

  const [selectedItemId, setSelectedItemId] =
    useState<string | null>(null);

  const [history, setHistory] =
    useState<VerificationRecord[]>([]);

  const [historyLoading, setHistoryLoading] =
    useState(false);

  const [historyReload, setHistoryReload] =
    useState(0);

  const [reviewSaving, setReviewSaving] =
    useState(false);

  const [reviewError, setReviewError] =
    useState<string | null>(null);

  const [evidenceReference, setEvidenceReference] =
    useState("");

  const [reviewNotes, setReviewNotes] =
    useState("");

  const [confirmedEvidence, setConfirmedEvidence] =
    useState(false);

  // ========================================
  // SELECTED CATALOG ITEM
  // ========================================

  const selectedItem = items.find(
    (item) => item.id === selectedItemId
  );

  const selectedIsDemo = selectedItem
    ? isDemo(selectedItem)
    : false;

  const verificationAction: VerificationAction =
    selectedItem?.priceVerifiedAtUtc
      ? "Revoked"
      : "Verified";

  // ========================================
  // 7. LOAD CATALOG FROM POSTGRESQL
  // ========================================

  useEffect(() => {
    const controller = new AbortController();

    async function loadCatalog() {
      setLoading(true);
      setError(null);

      try {
        const response = await fetch(
          "/api/repair-catalog",
          {
            credentials: "include",
            signal: controller.signal,
          }
        );

        if (!response.ok) {
          throw new Error(
            await readError(response)
          );
        }

        const result: unknown =
          await response.json();

        if (!Array.isArray(result)) {
          throw new Error(
            "Invalid catalog response."
          );
        }

        if (!controller.signal.aborted) {
          setItems(result as CatalogItem[]);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Could not load catalog."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      }
    }

    void loadCatalog();

    return () => controller.abort();
  }, [reloadKey]);

  // ========================================
  // 8. LOAD VERIFICATION HISTORY
  // ========================================

  useEffect(() => {
    if (!selectedItemId) {
      setHistory([]);
      return;
    }

    const controller = new AbortController();

    async function loadHistory() {
      setHistoryLoading(true);
      setReviewError(null);
      setHistory([]);

      try {
        const response = await fetch(
          `/api/repair-catalog/${selectedItemId}/verification/history`,
          {
            credentials: "include",
            signal: controller.signal,
          }
        );

        if (!response.ok) {
          throw new Error(
            await readError(response)
          );
        }

        const result: VerificationHistory =
          await response.json();

        if (!Array.isArray(result.records)) {
          throw new Error(
            "Invalid verification history."
          );
        }

        if (!controller.signal.aborted) {
          setHistory(result.records);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setReviewError(
            cause instanceof Error
              ? cause.message
              : "Could not load verification history."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setHistoryLoading(false);
        }
      }
    }

    void loadHistory();

    return () => controller.abort();
  }, [selectedItemId, historyReload]);

  // ========================================
  // 9. CATALOG SEARCH AND FILTER
  // ========================================

  const visibleItems = useMemo(() => {
    const query = search.trim().toLowerCase();

    return items.filter((item) => {
      if (
        filter !== "All" &&
        item.kind !== filter
      ) {
        return false;
      }

      return [
        item.code,
        item.name,
        item.description,
        item.priceSource ?? "",
      ]
        .join(" ")
        .toLowerCase()
        .includes(query);
    });
  }, [items, search, filter]);

  // ========================================
  // 10. CATALOG SUMMARY COUNTS
  // ========================================

  const partCount = items.filter(
    (item) => item.kind === "Part"
  ).length;

  const laborCount = items.filter(
    (item) => item.kind === "Labor"
  ).length;

  const unverifiedCount = items.filter(
    (item) =>
      !item.priceVerifiedAtUtc ||
      isDemo(item)
  ).length;

  // ========================================
  // 11. CSRF TOKEN HELPER
  // ========================================

  async function getCsrfToken(): Promise<string> {
    const response = await fetch(
      "/api/auth/csrf",
      {
        credentials: "include",
        cache: "no-store",
      }
    );

    if (!response.ok) {
      throw new Error(
        await readError(response)
      );
    }

    const result: {
      requestToken?: string;
    } = await response.json();

    if (!result.requestToken) {
      throw new Error(
        "CSRF token unavailable."
      );
    }

    return result.requestToken;
  }

  // ========================================
  // 12. CREATE A NEW CATALOG ITEM
  // ========================================

  async function createItem(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving) return;

    setCreateError(null);
    setNotice(null);

    const cleanCode = code.trim();
    const cleanName = name.trim();
    const cleanSource = source.trim();

    const priceSource = demo
      ? `DEMO - ${cleanSource}`
      : cleanSource;

    const amount = Number(price);

    // Validate code.

    if (
      !/^[A-Za-z0-9][A-Za-z0-9_-]{0,49}$/.test(
        cleanCode
      )
    ) {
      setCreateError(
        "Invalid catalog code."
      );
      return;
    }

    // Validate item name.

    if (
      cleanName.length < 2 ||
      cleanName.length > 200
    ) {
      setCreateError(
        "Name must be 2 to 200 characters."
      );
      return;
    }

    // Validate monetary value.

    if (
      !/^\d+(\.\d{1,2})?$/.test(price) ||
      !Number.isFinite(amount) ||
      amount <= 0 ||
      amount >= 1_000_000_000_000
    ) {
      setCreateError(
        "Enter a positive price with at most 2 decimal places."
      );
      return;
    }

    // Validate price source.

    if (
      priceSource.length < 5 ||
      priceSource.length > 300
    ) {
      setCreateError(
        "Provide a price source of 5 to 300 characters."
      );
      return;
    }

    // Validate currency.

    if (!/^[A-Za-z]{3}$/.test(currency)) {
      setCreateError(
        "Enter a valid three-letter currency code."
      );
      return;
    }

    setSaving(true);

    try {
      const token =
        await getCsrfToken();

      const response = await fetch(
        "/api/repair-catalog",
        {
          method: "POST",
          credentials: "include",

          headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": token,
          },

          body: JSON.stringify({
            code: cleanCode,
            name: cleanName,
            description: description.trim(),
            kind,

            unitOfMeasure:
              kind === "Part"
                ? "each"
                : "hour",

            unitPrice: amount,

            currencyCode:
              currency.toUpperCase(),

            priceSource,
          }),
        }
      );

      if (!response.ok) {
        throw new Error(
          await readError(response)
        );
      }

      setNotice(
        `${cleanCode} saved. Price is pending verification.`
      );

      setCode("");
      setName("");
      setDescription("");
      setPrice("");
      setSource("");
      setShowForm(false);

      setReloadKey(
        (value) => value + 1
      );
    } catch (cause) {
      setCreateError(
        cause instanceof Error
          ? cause.message
          : "Could not create catalog item."
      );
    } finally {
      setSaving(false);
    }
  }

  // ========================================
  // 13. OPEN PRICE VERIFICATION
  // ========================================

  function openReview(item: CatalogItem) {
    setSelectedItemId(item.id);
    setEvidenceReference("");
    setReviewNotes("");
    setConfirmedEvidence(false);
    setReviewError(null);

    setHistoryReload(
      (value) => value + 1
    );
  }

  // ========================================
  // 14. VERIFY OR REVOKE CATALOG PRICE
  // ========================================

  async function submitVerification(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (!selectedItem || reviewSaving) {
      return;
    }

    setReviewError(null);
    setNotice(null);

    // Demo pricing cannot be verified.

    if (
      verificationAction === "Verified" &&
      selectedIsDemo
    ) {
      setReviewError(
        "Demonstration prices cannot be verified."
      );
      return;
    }

    const reference =
      evidenceReference.trim();

    const notes =
      reviewNotes.trim();

    if (
      reference.length < 8 ||
      reference.length > 300
    ) {
      setReviewError(
        "Evidence reference must contain 8–300 characters."
      );
      return;
    }

    if (
      notes.length < 10 ||
      notes.length > 1000
    ) {
      setReviewError(
        "Notes must contain 10–1000 characters."
      );
      return;
    }

    if (
      verificationAction === "Verified" &&
      !confirmedEvidence
    ) {
      setReviewError(
        "Confirm you reviewed the genuine supporting price evidence."
      );
      return;
    }

    const confirmed = window.confirm(
      `${verificationAction} price for ${selectedItem.code}?\n\n` +
      "This will create an audit record."
    );

    if (!confirmed) return;

    setReviewSaving(true);

    try {
      const token =
        await getCsrfToken();

      const response = await fetch(
        `/api/repair-catalog/${selectedItem.id}/verification`,
        {
          method: "POST",
          credentials: "include",

          headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": token,
          },

          body: JSON.stringify({
            action: verificationAction,
            evidenceReference: reference,
            notes,

            confirmedEvidenceReviewed:
              confirmedEvidence,
          }),
        }
      );

      if (!response.ok) {
        throw new Error(
          await readError(response)
        );
      }

      setNotice(
        `${selectedItem.code}: ${verificationAction} action recorded.`
      );

      setEvidenceReference("");
      setReviewNotes("");
      setConfirmedEvidence(false);

      // Reload PostgreSQL data.

      setReloadKey(
        (value) => value + 1
      );

      setHistoryReload(
        (value) => value + 1
      );
    } catch (cause) {
      setReviewError(
        cause instanceof Error
          ? cause.message
          : "Could not save verification."
      );
    } finally {
      setReviewSaving(false);
    }
  }

  // ========================================
  // 15. USER INTERFACE
  // ========================================

  return (
    <section className="mx-auto max-w-[1450px] space-y-6 pb-10 text-white">

      {/* =====================================
          PAGE HEADER
      ===================================== */}

      <header className="flex flex-wrap items-start justify-between gap-4">

        <div>
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
            <Wrench size={17} />
            AutoOps Intelligence / Agent 03
          </p>

          <h1 className="mt-3 text-3xl font-bold">
            Repair Catalog
          </h1>

          <p className="mt-2 text-sm text-slate-400">
            Manage workshop parts, labor prices,
            and verification records.
          </p>
        </div>

        <div className="flex gap-3">

          <button
            type="button"
            onClick={() =>
              setReloadKey(
                (value) => value + 1
              )
            }
            disabled={loading}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200 disabled:opacity-50"
          >
            <RefreshCw size={17} />
            Refresh
          </button>

          <button
            type="button"
            onClick={() =>
              setShowForm(
                (value) => !value
              )
            }
            className="flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#061B2C]"
          >
            {showForm ? (
              <X size={17} />
            ) : (
              <Plus size={17} />
            )}

            {showForm
              ? "Close Form"
              : "Add Catalog Item"}
          </button>

        </div>
      </header>

      {/* =====================================
          PRICING SAFETY NOTICE
      ===================================== */}

      <div className="flex items-start gap-3 rounded-2xl border border-amber-400/25 bg-amber-400/10 p-4">

        <ShieldAlert
          size={20}
          className="mt-0.5 shrink-0 text-amber-300"
        />

        <div>
          <p className="font-semibold text-amber-200">
            Price Verification Policy
          </p>

          <p className="mt-1 text-sm leading-6 text-amber-100/80">
            Demonstration prices cannot be verified.
            Genuine prices require supporting supplier
            quotations or an approved workshop rate sheet.
            A recorded verification is a staff attestation,
            not independent supplier authentication.
          </p>
        </div>

      </div>

      {/* =====================================
          FEEDBACK MESSAGES
      ===================================== */}

      {error && (
        <p
          role="alert"
          className="rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
        >
          <AlertCircle
            size={17}
            className="mr-2 inline"
          />
          {error}
        </p>
      )}

      {notice && (
        <p
          role="status"
          className="rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-4 text-sm text-emerald-200"
        >
          <CheckCircle2
            size={17}
            className="mr-2 inline"
          />
          {notice}
        </p>
      )}

      {/* =====================================
          CATALOG SUMMARY CARDS
      ===================================== */}

      <div className="grid gap-4 sm:grid-cols-3">

        {[
          {
            label: "Parts",
            count: partCount,
            Icon: Package,
          },
          {
            label: "Labor Services",
            count: laborCount,
            Icon: Clock3,
          },
          {
            label: "Pending Verification",
            count: unverifiedCount,
            Icon: ShieldAlert,
          },
        ].map(({ label, count, Icon }) => (

          <div
            key={label}
            className={`${panel} p-5`}
          >
            <Icon
              size={23}
              className="text-cyan-400"
            />

            <p className="mt-4 text-xs text-slate-400">
              {label}
            </p>

            <p className="mt-1 text-3xl font-bold">
              {loading ? "—" : count}
            </p>
          </div>

        ))}

      </div>

      {/* =====================================
          ADD CATALOG ITEM FORM
      ===================================== */}

      {showForm && (

        <form
          onSubmit={(event) =>
            void createItem(event)
          }
          className={`${panel} space-y-5 p-6`}
        >

          <h2 className="text-xl font-bold">
            Add Catalog Item
          </h2>

          <div className="grid gap-4 md:grid-cols-2">

            <div>
              <label
                htmlFor="catalog-kind"
                className="mb-2 block text-sm"
              >
                Item Type
              </label>

              <select
                id="catalog-kind"
                value={kind}
                onChange={(event) =>
                  setKind(
                    event.target.value as CatalogKind
                  )
                }
                className={field}
              >
                <option value="Part">
                  Part
                </option>

                <option value="Labor">
                  Labor
                </option>
              </select>
            </div>

            <div>
              <label
                htmlFor="catalog-code"
                className="mb-2 block text-sm"
              >
                Item Code
              </label>

              <input
                id="catalog-code"
                required
                maxLength={50}
                value={code}
                onChange={(event) =>
                  setCode(event.target.value)
                }
                placeholder="DEMO-LABOR-01"
                className={field}
              />
            </div>

            <div>
              <label
                htmlFor="catalog-name"
                className="mb-2 block text-sm"
              >
                Name
              </label>

              <input
                id="catalog-name"
                required
                maxLength={200}
                value={name}
                onChange={(event) =>
                  setName(event.target.value)
                }
                className={field}
              />
            </div>

            <div>
              <label
                htmlFor="catalog-description"
                className="mb-2 block text-sm"
              >
                Description
              </label>

              <input
                id="catalog-description"
                maxLength={1000}
                value={description}
                onChange={(event) =>
                  setDescription(
                    event.target.value
                  )
                }
                className={field}
              />
            </div>

            <div>
              <label
                htmlFor="catalog-price"
                className="mb-2 block text-sm"
              >
                Price per{" "}
                {kind === "Part"
                  ? "item"
                  : "hour"}
              </label>

              <input
                id="catalog-price"
                required
                inputMode="decimal"
                value={price}
                onChange={(event) =>
                  setPrice(event.target.value)
                }
                placeholder="3500.00"
                className={field}
              />
            </div>

            <div>
              <label
                htmlFor="catalog-currency"
                className="mb-2 block text-sm"
              >
                Currency
              </label>

              <input
                id="catalog-currency"
                required
                maxLength={3}
                value={currency}
                onChange={(event) =>
                  setCurrency(
                    event.target.value.toUpperCase()
                  )
                }
                className={field}
              />
            </div>

          </div>

          <div>
            <label
              htmlFor="catalog-source"
              className="mb-2 block text-sm"
            >
              Price Source
            </label>

            <input
              id="catalog-source"
              required
              maxLength={290}
              value={source}
              onChange={(event) =>
                setSource(
                  event.target.value
                )
              }
              placeholder="Workshop rate sheet or development test data"
              className={field}
            />
          </div>

          <label className="flex items-start gap-3 rounded-xl border border-cyan-400/15 bg-[#091A2B] p-4">

            <input
              type="checkbox"
              checked={demo}
              onChange={(event) =>
                setDemo(
                  event.target.checked
                )
              }
              className="mt-1 accent-cyan-400"
            />

            <span className="text-sm">
              <strong>
                Demonstration / test pricing
              </strong>

              <span className="mt-1 block text-slate-400">
                Keep checked for fictional test data.
              </span>
            </span>

          </label>

          {createError && (
            <p
              role="alert"
              className="text-sm text-rose-300"
            >
              {createError}
            </p>
          )}

          <button
            type="submit"
            disabled={saving}
            className="rounded-xl bg-cyan-400 px-6 py-3 text-sm font-bold text-[#061B2C] disabled:opacity-50"
          >
            {saving
              ? "Saving..."
              : "Save Catalog Item"}
          </button>

        </form>
      )}

      {/* =====================================
          MULTI-AGENT WORKFLOW DASHBOARD
          ONLY ONE INSTANCE
      ===================================== */}

      <MultiAgentWorkflowPanel />

      {/* =====================================
          AGENT 3 — AI REPAIR ESTIMATOR
          ONLY ONE INSTANCE
      ===================================== */}

      <RepairEstimatorPanel />

      {/* =====================================
          WORKSHOP PRICE CATALOG
      ===================================== */}

      <section className={`${panel} overflow-hidden`}>

        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-white/10 p-5">

          <div>
            <h2 className="text-xl font-bold">
              Workshop Price Catalog
            </h2>

            <p className="mt-1 text-xs text-slate-400">
              Live catalog records from PostgreSQL
            </p>
          </div>

          <div className="flex flex-wrap gap-3">

            <select
              aria-label="Filter catalog"
              value={filter}
              onChange={(event) =>
                setFilter(
                  event.target.value as
                    "All" | CatalogKind
                )
              }
              className="rounded-xl border border-slate-600 bg-[#091A2B] px-3 py-2 text-sm"
            >
              <option value="All">
                All Types
              </option>

              <option value="Part">
                Parts
              </option>

              <option value="Labor">
                Labor
              </option>
            </select>

            <label className="flex items-center gap-2 rounded-xl border border-slate-600 bg-[#091A2B] px-3 py-2">

              <Search
                size={17}
                className="text-slate-400"
              />

              <input
                type="search"
                value={search}
                onChange={(event) =>
                  setSearch(
                    event.target.value
                  )
                }
                placeholder="Search catalog..."
                className="bg-transparent text-sm outline-none"
              />

            </label>

          </div>

        </div>

        {loading ? (

          <p className="p-8 text-center text-slate-400">
            Loading catalog...
          </p>

        ) : visibleItems.length === 0 ? (

          <p className="p-8 text-center text-slate-400">
            No catalog items found.
          </p>

        ) : (

          <div className="overflow-x-auto">

            <table className="w-full min-w-[850px] text-left text-sm">

              <thead className="bg-[#091A2B] text-xs uppercase text-slate-400">
                <tr>
                  <th className="px-5 py-4">
                    Item
                  </th>

                  <th className="px-5 py-4">
                    Type
                  </th>

                  <th className="px-5 py-4">
                    Price
                  </th>

                  <th className="px-5 py-4">
                    Verification
                  </th>

                  <th className="px-5 py-4">
                    Action
                  </th>
                </tr>
              </thead>

              <tbody>

                {visibleItems.map((item) => {
                  const demoItem = isDemo(item);

                  return (

                    <tr
                      key={item.id}
                      className="border-t border-white/10"
                    >

                      <td className="px-5 py-4">

                        <p className="font-semibold text-cyan-200">
                          {item.code}
                        </p>

                        <p className="mt-1">
                          {item.name}
                        </p>

                        <p className="mt-1 text-xs text-slate-400">
                          {item.priceSource ?? "No source"}
                        </p>

                      </td>

                      <td className="px-5 py-4">

                        {item.kind}

                        <span className="text-slate-400">
                          {" "}/ {item.unitOfMeasure}
                        </span>

                      </td>

                      <td className="px-5 py-4 font-semibold">

                        {priceLabel(
                          item.currencyCode,
                          item.unitPrice
                        )}

                      </td>

                      <td className="px-5 py-4">

                        <span
                          className={`rounded-full border px-3 py-1 text-xs ${
                            demoItem ||
                            !item.priceVerifiedAtUtc
                              ? "border-amber-400/30 bg-amber-400/10 text-amber-200"
                              : "border-emerald-400/30 bg-emerald-400/10 text-emerald-200"
                          }`}
                        >
                          {demoItem
                            ? "Demo / Unverified"
                            : item.priceVerifiedAtUtc
                            ? "Verified"
                            : "Pending Verification"}
                        </span>

                      </td>

                      <td className="px-5 py-4">

                        <button
                          type="button"
                          onClick={() =>
                            openReview(item)
                          }
                          className="rounded-lg border border-cyan-400/30 px-4 py-2 text-xs font-semibold text-cyan-200 hover:bg-cyan-400/10"
                        >
                          Review Price
                        </button>

                      </td>

                    </tr>

                  );
                })}

              </tbody>

            </table>

          </div>

        )}

        <p className="border-t border-white/10 px-5 py-3 text-xs text-slate-400">
          Showing {visibleItems.length} of {items.length} items
        </p>

      </section>

      {/* =====================================
          PRICE VERIFICATION & AUDIT
      ===================================== */}

      {selectedItem && (

        <section
          className={`${panel} space-y-5 p-5 sm:p-6`}
        >

          <div className="flex flex-wrap items-start justify-between gap-3">

            <div>

              <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-wider text-cyan-400">

                <ShieldCheck size={18} />

                Price Verification & Audit

              </p>

              <h2 className="mt-3 text-xl font-bold">
                {selectedItem.code}
              </h2>

              <p className="mt-2 text-sm text-slate-400">

                {selectedItem.name}

                {" · "}

                {priceLabel(
                  selectedItem.currencyCode,
                  selectedItem.unitPrice
                )}

              </p>

            </div>

            <button
              type="button"
              onClick={() =>
                setSelectedItemId(null)
              }
              disabled={reviewSaving}
              aria-label="Close price review"
              className="rounded-lg border border-white/20 p-2 disabled:opacity-50"
            >
              <X size={18} />
            </button>

          </div>

          {/* DEMO PRICE WARNING */}

          {selectedIsDemo && (

            <div className="flex items-start gap-3 rounded-xl border border-amber-400/30 bg-amber-400/10 p-4">

              <AlertTriangle
                size={19}
                className="shrink-0 text-amber-300"
              />

              <p className="text-sm text-amber-100">
                This is demonstration pricing.
                It cannot be verified as genuine
                workshop pricing.
              </p>

            </div>

          )}

          {/* =================================
              VERIFICATION FORM
          ================================= */}

          <form
            onSubmit={(event) =>
              void submitVerification(event)
            }
            className="space-y-4"
          >

            <h3 className="flex items-center gap-2 font-semibold">

              <FileCheck2
                size={19}
                className="text-cyan-400"
              />

              {verificationAction === "Verified"
                ? "Verify Genuine Price"
                : "Revoke Price Verification"}

            </h3>

            <div>

              <label
                htmlFor="verification-reference"
                className="mb-2 block text-sm"
              >
                Evidence Reference
              </label>

              <input
                id="verification-reference"
                value={evidenceReference}
                onChange={(event) =>
                  setEvidenceReference(
                    event.target.value
                  )
                }
                maxLength={300}
                required
                disabled={
                  reviewSaving ||
                  (
                    selectedIsDemo &&
                    verificationAction === "Verified"
                  )
                }
                placeholder="Actual quotation or rate-sheet reference"
                className={field}
              />

            </div>

            <div>

              <label
                htmlFor="verification-notes"
                className="mb-2 block text-sm"
              >
                Review Notes
              </label>

              <textarea
                id="verification-notes"
                rows={3}
                maxLength={1000}
                required
                value={reviewNotes}
                onChange={(event) =>
                  setReviewNotes(
                    event.target.value
                  )
                }
                disabled={
                  reviewSaving ||
                  (
                    selectedIsDemo &&
                    verificationAction === "Verified"
                  )
                }
                placeholder="Describe the evidence checked and the reason for your decision."
                className={field}
              />

            </div>

            {verificationAction === "Verified" &&
              !selectedIsDemo && (

                <label className="flex items-start gap-3 rounded-xl border border-white/10 bg-[#091A2B] p-4">

                  <input
                    type="checkbox"
                    checked={confirmedEvidence}
                    onChange={(event) =>
                      setConfirmedEvidence(
                        event.target.checked
                      )
                    }
                    className="mt-1 accent-cyan-400"
                  />

                  <span className="text-sm">
                    I confirm that I have reviewed
                    genuine supporting pricing evidence.
                  </span>

                </label>

              )}

            {reviewError && (

              <p
                role="alert"
                className="rounded-xl border border-rose-400/30 bg-rose-400/10 p-3 text-sm text-rose-200"
              >
                {reviewError}
              </p>

            )}

            <button
              type="submit"
              disabled={
                reviewSaving ||
                (
                  selectedIsDemo &&
                  verificationAction === "Verified"
                )
              }
              className="rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#061B2C] disabled:cursor-not-allowed disabled:opacity-40"
            >

              {reviewSaving
                ? "Recording..."
                : verificationAction === "Verified"
                ? "Record Price Verification"
                : "Revoke Verification"}

            </button>

          </form>

          {/* =================================
              VERIFICATION AUDIT HISTORY
          ================================= */}

          <div className="border-t border-white/10 pt-5">

            <div className="flex items-center justify-between gap-3">

              <h3 className="flex items-center gap-2 text-lg font-bold">

                <History
                  size={19}
                  className="text-cyan-400"
                />

                Verification History

              </h3>

              <button
                type="button"
                onClick={() =>
                  setHistoryReload(
                    (value) => value + 1
                  )
                }
                className="text-xs font-semibold text-cyan-300"
              >
                Refresh History
              </button>

            </div>

            {historyLoading ? (

              <p className="mt-4 text-sm text-slate-400">
                Loading history...
              </p>

            ) : history.length === 0 ? (

              <p className="mt-4 rounded-xl border border-dashed border-white/15 p-5 text-sm text-slate-400">
                No verification actions recorded
                for this catalog item.
              </p>

            ) : (

              <div className="mt-4 space-y-3">

                {history.map((record) => (

                  <article
                    key={record.id}
                    className="rounded-xl border border-white/10 bg-[#091A2B] p-4"
                  >

                    <div className="flex flex-wrap items-center justify-between gap-3">

                      <span
                        className={
                          record.action === "Verified"
                            ? "font-semibold text-emerald-300"
                            : "font-semibold text-amber-300"
                        }
                      >
                        {record.action}
                      </span>

                      <span className="text-xs text-slate-400">

                        {new Date(
                          record.createdAtUtc
                        ).toLocaleString()}

                      </span>

                    </div>

                    <p className="mt-3 text-sm">
                      {record.notes}
                    </p>

                    <p className="mt-2 break-words text-xs text-slate-400">
                      Evidence: {record.evidenceReference}
                    </p>

                    <p className="mt-2 text-xs text-slate-400">

                      Price snapshot:{" "}

                      {priceLabel(
                        record.currencyCodeSnapshot,
                        record.unitPriceSnapshot
                      )}

                    </p>

                    <p className="mt-2 break-all text-xs text-slate-500">
                      Reviewer: {record.performedByUserId}
                    </p>

                  </article>

                ))}

              </div>

            )}

          </div>

        </section>

      )}

    </section>
  );
}

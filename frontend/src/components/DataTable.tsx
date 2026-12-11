import type { ReactNode } from "react";
import type { ApiError } from "../api";
import { Icon } from "./Icon";
import { EmptyState, ErrorState, Skeleton } from "./ui";

export type Column<T> = { header: string; cell: (row: T) => ReactNode; align?: "right"; className?: string };

type Props<T> = {
  columns: Column<T>[];
  rows?: T[];
  rowKey: (row: T) => string;
  loading?: boolean;
  error?: ApiError;
  empty?: string;
  /** Optional call to action shown in the empty state, e.g. a "New product" button. */
  emptyAction?: ReactNode;
  onRetry?: () => void;
  page?: { page: number; pageSize: number; totalCount: number; onPage: (page: number) => void };
};

/** Table with the loading, error, empty and pagination states every list page needs. */
export function DataTable<T>({ columns, rows, rowKey, loading, error, empty = "Nothing to show.", emptyAction, onRetry, page }: Props<T>) {
  const pages = page ? Math.max(1, Math.ceil(page.totalCount / page.pageSize)) : 1;
  const firstLoad = loading && !rows?.length;

  if (error) return <div className="table-wrap"><ErrorState message={error.message} onRetry={onRetry} /></div>;

  return (
    <div className="table-wrap">
      <div className="table-scroll">
        <table aria-busy={loading}>
          <thead>
            <tr>
              {columns.map((c) => (
                <th key={c.header} className={c.align}>
                  {c.header}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {firstLoad &&
              Array.from({ length: 6 }, (_, i) => (
                <tr key={i} className="skeleton-row">
                  {columns.map((c) => (
                    <td key={c.header}>
                      <Skeleton width={c.header ? "70%" : 48} />
                    </td>
                  ))}
                </tr>
              ))}
            {rows?.map((row) => (
              <tr key={rowKey(row)}>
                {columns.map((c) => (
                  <td key={c.header} className={[c.align, c.className].filter(Boolean).join(" ") || undefined}>
                    {c.cell(row)}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!loading && !rows?.length && <EmptyState title={empty} action={emptyAction} />}
      {page && page.totalCount > 0 && (
        <div className="pager">
          <span>
            Showing {(page.page - 1) * page.pageSize + 1}–{Math.min(page.page * page.pageSize, page.totalCount)} of {page.totalCount.toLocaleString()}
          </span>
          <button className="icon-btn" aria-label="Previous page" disabled={page.page <= 1 || loading} onClick={() => page.onPage(page.page - 1)}>
            <Icon name="chevronLeft" size={16} />
          </button>
          <span className="pager-page">
            {page.page} / {pages}
          </span>
          <button className="icon-btn" aria-label="Next page" disabled={page.page >= pages || loading} onClick={() => page.onPage(page.page + 1)}>
            <Icon name="chevronRight" size={16} />
          </button>
        </div>
      )}
    </div>
  );
}

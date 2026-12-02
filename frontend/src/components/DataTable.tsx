import type { ReactNode } from "react";
import type { ApiError } from "../api";

export type Column<T> = { header: string; cell: (row: T) => ReactNode; align?: "right" };

type Props<T> = {
  columns: Column<T>[];
  rows?: T[];
  rowKey: (row: T) => string;
  loading?: boolean;
  error?: ApiError;
  empty?: string;
  onRetry?: () => void;
  page?: { page: number; pageSize: number; totalCount: number; onPage: (page: number) => void };
};

/** Table with the loading, error, empty and pagination states every list page needs. */
export function DataTable<T>({ columns, rows, rowKey, loading, error, empty = "Nothing to show.", onRetry, page }: Props<T>) {
  const pages = page ? Math.max(1, Math.ceil(page.totalCount / page.pageSize)) : 1;

  return (
    <div className="table-wrap">
      {error ? (
        <div className="state error" role="alert">
          <p>{error.message}</p>
          {onRetry && <button onClick={onRetry}>Try again</button>}
        </div>
      ) : (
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
            {rows?.map((row) => (
              <tr key={rowKey(row)}>
                {columns.map((c) => (
                  <td key={c.header} className={c.align}>
                    {c.cell(row)}
                  </td>
                ))}
              </tr>
            ))}
            {!rows?.length && (
              <tr>
                <td colSpan={columns.length} className="state">
                  {loading ? "Loading…" : empty}
                </td>
              </tr>
            )}
          </tbody>
        </table>
      )}
      {page && !error && page.totalCount > 0 && (
        <div className="pager">
          <span>
            {page.totalCount} total · page {page.page} of {pages}
          </span>
          <button disabled={page.page <= 1 || loading} onClick={() => page.onPage(page.page - 1)}>
            Previous
          </button>
          <button disabled={page.page >= pages || loading} onClick={() => page.onPage(page.page + 1)}>
            Next
          </button>
        </div>
      )}
    </div>
  );
}

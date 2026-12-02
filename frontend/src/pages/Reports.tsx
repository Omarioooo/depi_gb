// Not connected yet: the Reporting service does not exist.
const reports = [
  ["Inventory summary", "Active products, stock quantities and low-stock items."],
  ["Inventory report", "Stock by product, category, location and status. CSV export."],
  ["Stock movements", "All movements in a date range. CSV export."],
  ["Low stock", "Locations below their threshold, with current quantities."],
];

export function Reports() {
  return (
    <>
      <h1>Reports</h1>
      <p className="banner" role="status">
        Reports are not available yet. They will work once the Reporting service is running.
      </p>
      <section className="cards">
        {reports.map(([title, text]) => (
          <article key={title} className="panel">
            <h2>{title}</h2>
            <p className="muted">{text}</p>
            <button disabled>Download CSV</button>
          </article>
        ))}
      </section>
    </>
  );
}

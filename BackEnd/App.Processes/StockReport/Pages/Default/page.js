// Stock report: changing the search, Show or Warehouse fills the list again 300 ms after the change (EXPERIENCE.md "Find
// row"); the product's Refresh stays. The page is drawn once (the report has no page rules), so this is wired once.
export default function (page) {
  if (page.root.dataset.refills) return;
  page.root.dataset.refills = "1";
  let timer = 0;
  page.on("change", () => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => page.refreshLists(), 300);
  });
}

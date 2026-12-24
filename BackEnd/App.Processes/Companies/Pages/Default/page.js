// Companies: the list fills again 300 ms after one of its Find fields changes (the product's Refresh stays for a reload by
// hand). The page is not drawn again on a change (the list has no worked-out fields), so this runs once and listens.
export default function (page) {
  let timer = 0;
  page.on("change", () => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => page.refreshLists(), 300);
  });
}

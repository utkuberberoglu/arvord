// Reorder suggestions: changing one of the Find row's fields fills the list again after a short pause (the product's Refresh stays).
export default function (page) {
  let timer = 0;
  page.on("change", () => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => page.refreshLists(), 300);
  });
}

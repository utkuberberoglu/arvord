// What the browser gives the pages' modules and Node does not, so they load here as they do there: a window (no mobile
// app's channel on it), the page's address, and no BroadcastChannel (it would keep the test run open).
globalThis.window ??= globalThis;
globalThis.location ??= new URL("https://localhost:7288/index.html");
delete globalThis.BroadcastChannel;

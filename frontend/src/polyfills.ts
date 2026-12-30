// The build tool converts new syntax for the 2020 LG TV (Chromium 68) but not missing functions.
if (!Promise.allSettled) {
  Promise.allSettled = ((items: Iterable<unknown>) =>
    Promise.all(
      Array.from(items, (item) =>
        Promise.resolve(item).then(
          (value) => ({ status: 'fulfilled', value }),
          (reason) => ({ status: 'rejected', reason }),
        ),
      ),
    )) as typeof Promise.allSettled;
}
export {};

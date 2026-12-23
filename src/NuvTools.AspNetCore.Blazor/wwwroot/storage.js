// Storage.length is a property, and JS interop before .NET 10 can only call functions; reading it
// here avoids eval, which a Content Security Policy without 'unsafe-eval' blocks.
export function length(storageName) {
    return window[storageName].length;
}

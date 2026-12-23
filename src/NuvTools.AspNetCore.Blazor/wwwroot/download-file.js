// Chunks of the downloads in progress, by download id: two downloads at once do not mix, and one
// that is abandoned midway leaves nothing behind for the next.
const _downloads = new Map();

function toBytes(base64Data) {
    const raw = atob(base64Data);
    const bytes = new Uint8Array(raw.length);
    for (let i = 0; i < raw.length; i++) {
        bytes[i] = raw.charCodeAt(i);
    }
    return bytes;
}

function triggerDownload(blob, fileName) {
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = fileName ?? "";
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);
}

export function downloadBase64(fileName, base64Data, contentType) {
    triggerDownload(new Blob([toBytes(base64Data)], { type: contentType }), fileName);
}

export function addChunk(id, base64Chunk) {
    let chunks = _downloads.get(id);
    if (!chunks) _downloads.set(id, chunks = []);
    // Each chunk is whole Base64 (the chunk size is a multiple of 3 bytes), so it decodes on its own.
    chunks.push(toBytes(base64Chunk));
}

export function downloadFromChunks(id, fileName, contentType) {
    const chunks = _downloads.get(id) ?? [];
    _downloads.delete(id);
    triggerDownload(new Blob(chunks, { type: contentType }), fileName);
}

export function discard(id) {
    _downloads.delete(id);
}

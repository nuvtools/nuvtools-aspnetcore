class SignaturePadInstance {

    constructor(canvas, options, dotNet) {
        this._canvas = canvas;
        this._options = options || {};
        this._dotNet = dotNet;
        // Every stroke as its points, in CSS pixels: the buffer can be rebuilt at any size or pixel
        // ratio by drawing them again, with no blur.
        this._paths = [];
        this._drawing = false;

        this._onDown = event => this._down(event);
        this._onMove = event => this._move(event);
        this._onUp = event => this._up(event);
        this._onResize = () => this._resize();

        canvas.addEventListener("pointerdown", this._onDown);
        canvas.addEventListener("pointermove", this._onMove);
        canvas.addEventListener("pointerup", this._onUp);
        canvas.addEventListener("pointercancel", this._onUp);
        canvas.addEventListener("pointerleave", this._onUp);

        // The window event covers a change of pixel ratio (zoom, another screen). The observer covers
        // the element itself: a layout change, or a pad created hidden (closed dialog, inactive tab)
        // that only gets its size when shown.
        window.addEventListener("resize", this._onResize);
        if (typeof ResizeObserver !== "undefined") {
            this._observer = new ResizeObserver(this._onResize);
            this._observer.observe(canvas);
        }

        this._resize();
    }

    // The drawing buffer follows the element's size times the device pixel ratio, so strokes stay
    // sharp on high-density screens. Setting a canvas size erases it, so the buffer is only rebuilt
    // when the size really changed (a phone fires resize just for hiding its address bar), and the
    // strokes are drawn again.
    _resize() {
        const canvas = this._canvas;
        if (!canvas) return;

        const ratio = Math.max(window.devicePixelRatio || 1, 1);
        const rect = canvas.getBoundingClientRect();
        const width = Math.max(Math.round(rect.width * ratio), 1);
        const height = Math.max(Math.round(rect.height * ratio), 1);

        if (canvas.width === width && canvas.height === height && this._ratio === ratio) return;

        canvas.width = width;
        canvas.height = height;
        this._ratio = ratio;

        this._redraw();
    }

    _redraw() {
        const context = this._canvas.getContext("2d");
        context.setTransform(this._ratio, 0, 0, this._ratio, 0, 0);
        this._paintBackground();

        for (const path of this._paths) {
            this._dot(path[0]);
            for (let i = 1; i < path.length; i++) this._segment(path[i - 1], path[i]);
        }
    }

    _paintBackground() {
        const canvas = this._canvas;
        const context = canvas.getContext("2d");
        context.save();
        context.setTransform(1, 0, 0, 1, 0, 0);
        context.clearRect(0, 0, canvas.width, canvas.height);
        if (this._options.backgroundColor) {
            context.fillStyle = this._options.backgroundColor;
            context.fillRect(0, 0, canvas.width, canvas.height);
        }
        context.restore();
    }

    // A tap leaves a dot, so a signature made of dots is still a signature.
    _dot(point) {
        const context = this._canvas.getContext("2d");
        context.fillStyle = this._options.penColor || "#111111";
        context.beginPath();
        context.arc(point.x, point.y, (this._options.penWidth || 2.5) / 2, 0, Math.PI * 2);
        context.fill();
    }

    _segment(from, to) {
        const context = this._canvas.getContext("2d");
        context.strokeStyle = this._options.penColor || "#111111";
        context.lineWidth = this._options.penWidth || 2.5;
        context.lineCap = "round";
        context.lineJoin = "round";
        context.beginPath();
        context.moveTo(from.x, from.y);
        context.lineTo(to.x, to.y);
        context.stroke();
    }

    _point(event) {
        const rect = this._canvas.getBoundingClientRect();
        return { x: event.clientX - rect.left, y: event.clientY - rect.top };
    }

    _down(event) {
        event.preventDefault();
        this._canvas.setPointerCapture?.(event.pointerId);

        if (this._paths.length === 0 && this._dotNet)
            this._dotNet.invokeMethodAsync("NotifyStartedAsync").catch(() => { });

        const point = this._point(event);
        this._drawing = true;
        this._paths.push([point]);
        this._dot(point);
    }

    _move(event) {
        if (!this._drawing) return;
        event.preventDefault();

        const path = this._paths[this._paths.length - 1];
        const point = this._point(event);
        this._segment(path[path.length - 1], point);
        path.push(point);
    }

    _up() {
        this._drawing = false;
    }

    clear() {
        this._paths = [];
        this._drawing = false;
        this._paintBackground();
    }

    isEmpty() {
        return this._paths.length === 0;
    }

    // The image goes back as a stream reference, which the framework sends in chunks: as a plain
    // return value it would be one message, above what Blazor Server accepts by default (32 KB).
    async capture() {
        if (this._paths.length === 0) return null;

        const canvas = this._canvas;
        const strokes = this._paths.length;
        const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/png"));
        if (!blob) return null;

        return {
            stream: DotNet.createJSStreamReference(blob),
            contentType: blob.type,
            width: canvas.width,
            height: canvas.height,
            strokes: strokes
        };
    }

    dispose() {
        const canvas = this._canvas;
        if (canvas) {
            canvas.removeEventListener("pointerdown", this._onDown);
            canvas.removeEventListener("pointermove", this._onMove);
            canvas.removeEventListener("pointerup", this._onUp);
            canvas.removeEventListener("pointercancel", this._onUp);
            canvas.removeEventListener("pointerleave", this._onUp);
        }
        window.removeEventListener("resize", this._onResize);
        this._observer?.disconnect();
        this._observer = null;
        this._canvas = null;
        this._dotNet = null;
    }
}

export function create(canvas, options, dotNet) {
    return new SignaturePadInstance(canvas, options, dotNet);
}

class SignaturePadInstance {

    constructor(canvas, options, dotNet) {
        this._canvas = canvas;
        this._options = options || {};
        this._dotNet = dotNet;
        this._strokes = 0;
        this._drawing = false;
        this._last = null;

        this._onDown = event => this._down(event);
        this._onMove = event => this._move(event);
        this._onUp = event => this._up(event);
        this._onResize = () => this._resize();

        canvas.addEventListener("pointerdown", this._onDown);
        canvas.addEventListener("pointermove", this._onMove);
        canvas.addEventListener("pointerup", this._onUp);
        canvas.addEventListener("pointercancel", this._onUp);
        canvas.addEventListener("pointerleave", this._onUp);
        window.addEventListener("resize", this._onResize);

        this._resize();
    }

    // The drawing buffer follows the element's size times the device pixel ratio, so strokes stay
    // sharp on high-density screens. Resizing clears the pad: scaling old strokes would blur them.
    _resize() {
        const canvas = this._canvas;
        const ratio = Math.max(window.devicePixelRatio || 1, 1);
        const rect = canvas.getBoundingClientRect();

        canvas.width = Math.max(Math.round(rect.width * ratio), 1);
        canvas.height = Math.max(Math.round(rect.height * ratio), 1);

        const context = canvas.getContext("2d");
        context.setTransform(ratio, 0, 0, ratio, 0, 0);
        this._paintBackground();
        this._strokes = 0;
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

    _point(event) {
        const rect = this._canvas.getBoundingClientRect();
        return { x: event.clientX - rect.left, y: event.clientY - rect.top };
    }

    _down(event) {
        event.preventDefault();
        this._canvas.setPointerCapture?.(event.pointerId);

        if (this._strokes === 0 && this._dotNet)
            this._dotNet.invokeMethodAsync("NotifyStartedAsync").catch(() => { });

        this._drawing = true;
        this._strokes++;
        this._last = this._point(event);

        // A tap leaves a dot, so a signature made of dots is still a signature.
        const context = this._canvas.getContext("2d");
        context.fillStyle = this._options.penColor || "#111111";
        context.beginPath();
        context.arc(this._last.x, this._last.y, (this._options.penWidth || 2.5) / 2, 0, Math.PI * 2);
        context.fill();
    }

    _move(event) {
        if (!this._drawing) return;
        event.preventDefault();

        const point = this._point(event);
        const context = this._canvas.getContext("2d");
        context.strokeStyle = this._options.penColor || "#111111";
        context.lineWidth = this._options.penWidth || 2.5;
        context.lineCap = "round";
        context.lineJoin = "round";
        context.beginPath();
        context.moveTo(this._last.x, this._last.y);
        context.lineTo(point.x, point.y);
        context.stroke();

        this._last = point;
    }

    _up() {
        this._drawing = false;
        this._last = null;
    }

    clear() {
        this._paintBackground();
        this._strokes = 0;
    }

    isEmpty() {
        return this._strokes === 0;
    }

    capture() {
        if (this._strokes === 0) return null;

        return {
            dataUrl: this._canvas.toDataURL("image/png"),
            width: this._canvas.width,
            height: this._canvas.height,
            strokes: this._strokes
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
        this._canvas = null;
        this._dotNet = null;
    }
}

export function create(canvas, options, dotNet) {
    return new SignaturePadInstance(canvas, options, dotNet);
}

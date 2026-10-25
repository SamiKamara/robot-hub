"""Explicit Manual Control process entry point; never started by browsing."""
if __name__ == '__main__':
    # Warm native dependencies before the redirected stdin reader (Windows).
    import contextlib
    import io
    from spot_bridge import SpotBridge, StartupError, run
    try:
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            import numpy
    except Exception:
        def unavailable(): raise StartupError('runtime','sdk_failure')
        from spot_manual import SpotManualBridge
        run(bridge=SpotManualBridge(sdk_factory=unavailable))
    else:
        from spot_manual import SpotManualBridge
        run(bridge=SpotManualBridge())

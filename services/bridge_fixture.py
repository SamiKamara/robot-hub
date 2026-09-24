"""Local stdio lifecycle fixture. No SDK imports, network, or physical commands."""
import sys

generation, mode = sys.argv[1:]
if mode == "crash":
    sys.exit(7)
print("ready " + ("stale" if mode == "stale" else generation), flush=True)
for line in sys.stdin:
    if line.strip() == "stop " + generation:
        print("stopped " + generation, flush=True)
        sys.exit(0)
sys.exit(2)

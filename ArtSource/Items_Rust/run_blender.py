"""Entry point for a clean command-line batch or a locally selected Blender MCP session."""
import sys
from pathlib import Path
src=Path(__file__).resolve().parent
if str(src) not in sys.path:sys.path.insert(0,str(src))
import export
export.run(sys.argv[sys.argv.index('--')+1:])

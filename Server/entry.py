# -I disables user site and inherited PYTHON* configuration. Add only the installed, root-owned code.
import os
import runpy
import sys
sys.dont_write_bytecode=True
root=os.path.dirname(os.path.realpath(__file__))
sys.path.insert(0,root)
runpy.run_path(os.path.join(root,"service.py"),run_name="__main__")

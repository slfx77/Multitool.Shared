"""Capture only an explicitly owned GUI window, after verifying its visible bounds."""
import ctypes
from ctypes import wintypes as w
from pathlib import Path
import sys,time
from PIL import ImageGrab
u=ctypes.WinDLL('user32',use_last_error=True)
u.GetWindowThreadProcessId.argtypes=[w.HWND,ctypes.POINTER(w.DWORD)]
u.SetWindowPos.argtypes=[w.HWND,w.HWND,ctypes.c_int,ctypes.c_int,ctypes.c_int,ctypes.c_int,w.UINT]
u.GetWindowRect.argtypes=[w.HWND,ctypes.POINTER(w.RECT)]
u.WindowFromPoint.argtypes=[w.POINT];u.WindowFromPoint.restype=w.HWND
u.ShowWindow.argtypes=[w.HWND,ctypes.c_int]
hwnd=int(sys.argv[1]);owned_pid=int(sys.argv[2]);pid=w.DWORD()
u.GetWindowThreadProcessId(hwnd,ctypes.byref(pid));assert pid.value==owned_pid,'Window ownership changed'
try:
    u.ShowWindow(hwnd,9)
    assert u.SetWindowPos(hwnd,w.HWND(-1),0,0,0,0,0x53),'Could not expose owned window'
    time.sleep(.5)
    rect=w.RECT();assert u.GetWindowRect(hwnd,ctypes.byref(rect))
    for x,y in [(rect.left+24,rect.top+48),(rect.right-24,rect.top+48),(rect.left+24,rect.bottom-24),(rect.right-24,rect.bottom-24),((rect.left+rect.right)//2,(rect.top+rect.bottom)//2)]:
        hit=u.WindowFromPoint(w.POINT(x,y));u.GetWindowThreadProcessId(hit,ctypes.byref(pid));assert pid.value==owned_pid,'Another window obscures the capture'
    shot=ImageGrab.grab(bbox=(rect.left+8,rect.top,rect.right-8,rect.bottom-8),all_screens=True)
    assert any(low!=high for low,high in shot.convert('RGB').getextrema()),'Capture contains no rendered content'
    shot.save(Path(sys.argv[3]))
finally:
    u.SetWindowPos(hwnd,w.HWND(-2),0,0,0,0,0x13)

@echo off
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0install_gui.ps1" -InitialAction Uninstall

@echo off
rem Duplo clique: baixa e abre o .exe de teste de um PR, ou do dev (digite dev).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0testar-pr.ps1"
if errorlevel 1 pause

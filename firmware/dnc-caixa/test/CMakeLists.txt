# Testes do núcleo do firmware no PC (sem placa). Fora da .sln e do CI.
cmake_minimum_required(VERSION 3.16)
project(dnc_caixa_tests CXX)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
add_executable(dnc_tests
    test_dnc.cpp
    ../core/dnc_profile.cpp
    ../core/dnc_text.cpp
    ../core/dnc_sender.cpp)
target_include_directories(dnc_tests PRIVATE ../core)
target_compile_options(dnc_tests PRIVATE -Wall -Wextra -Werror)

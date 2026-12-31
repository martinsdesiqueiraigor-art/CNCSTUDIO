# STEP-PONTE-01: DLL pequena que lê as faces do STEP com o OpenCASCADE do pacote OcctNet.Wrapper (7.9.3).
# Só os cabeçalhos e as bibliotecas de ligação vêm de fora; nenhuma DLL nova é distribuída.
#   cmake -S src/CncStudio.Step.Native -B build -DOCCT_INCLUDE=<pasta dos .hxx> -DOCCT_LIB=<pasta dos .lib ou .so>
cmake_minimum_required(VERSION 3.20)
project(CasillasStep LANGUAGES CXX)

set(OCCT_INCLUDE "" CACHE PATH "Cabeçalhos do OpenCASCADE 7.9.3")
set(OCCT_LIB "" CACHE PATH "Bibliotecas de ligação do OpenCASCADE 7.9.3")
if(NOT EXISTS "${OCCT_INCLUDE}/Standard_Version.hxx")
  message(FATAL_ERROR "OCCT_INCLUDE não aponta para os cabeçalhos do OpenCASCADE.")
endif()

# A versão tem de ser a mesma das DLLs do pacote: outra pode ligar e falhar só na execução
file(STRINGS "${OCCT_INCLUDE}/Standard_Version.hxx" VERSAO REGEX "define OCC_VERSION_COMPLETE")
if(NOT VERSAO MATCHES "\"7\\.9\\.3\"")
  message(FATAL_ERROR "Preciso do OpenCASCADE 7.9.3 e achei: ${VERSAO}")
endif()

add_library(CasillasStep SHARED ponte.cpp)
target_compile_features(CasillasStep PRIVATE cxx_std_17)
set_target_properties(CasillasStep PROPERTIES CXX_VISIBILITY_PRESET hidden BUILD_RPATH "$ORIGIN" BUILD_RPATH_USE_ORIGIN ON SKIP_BUILD_RPATH OFF)
target_include_directories(CasillasStep SYSTEM PRIVATE "${OCCT_INCLUDE}")
target_link_directories(CasillasStep PRIVATE "${OCCT_LIB}")
target_link_libraries(CasillasStep PRIVATE
  TKDESTEP TKXSBase TKMesh TKTopAlgo TKBRep TKGeomBase TKG3d TKMath TKernel)
if(MSVC)
  target_compile_options(CasillasStep PRIVATE /W4 /WX /external:W0 /utf-8 /EHsc)
  # O pacote traz o msvcp140.dll 14.38: sem isto, um std::mutex compilado com a versão nova falha nele
  target_compile_definitions(CasillasStep PRIVATE NOMINMAX _DISABLE_CONSTEXPR_MUTEX_CONSTRUCTOR)
else()
  target_compile_options(CasillasStep PRIVATE -Wall -Wextra -Werror)
  target_link_options(CasillasStep PRIVATE -Wl,--no-undefined -Wl,--allow-shlib-undefined)
endif()

idf_component_register(
    SRCS "app_main.cpp" "disk.cpp" "jobs.cpp" "ui.cpp" "font_pt_18.c" "font_pt_22.c" "font_pt_32.c"
         "../core/dnc_profile.cpp" "../core/dnc_text.cpp" "../core/dnc_sender.cpp"
    INCLUDE_DIRS "." "../core"
    PRIV_REQUIRES nvs_flash esp_driver_uart esp_timer fatfs vfs)
target_compile_options(${COMPONENT_LIB} PRIVATE -Wall -Wextra -Werror)

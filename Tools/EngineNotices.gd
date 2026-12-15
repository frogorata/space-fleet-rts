extends SceneTree

func _init() -> void:
    var file = FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
    if not file:
        quit(1)
        return
    file.store_line(Engine.get_license_text())
    for item in Engine.get_copyright_info():
        file.store_line("\n" + item.name)
        for part in item.parts:
            file.store_line(", ".join(part.files))
            file.store_line("\n".join(part.copyright))
            file.store_line(part.license)
    for name in Engine.get_license_info():
        file.store_line("\n" + name + "\n" + Engine.get_license_info()[name])
    file.close()
    quit()

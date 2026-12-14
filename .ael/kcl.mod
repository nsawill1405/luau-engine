[package]
name = "luau_engine"
edition = "v0.13.3"
version = "0.1.0"

[dependencies]
ael = { path = ".gen/ael" }
packs = { path = ".gen/packs" }

[ael]
ignore = [
    "tests/**",
    "artifacts/**",
    "src/**/obj/**",
    "src/**/bin/**",
    "tools/**/obj/**",
    "tools/**/bin/**",
]

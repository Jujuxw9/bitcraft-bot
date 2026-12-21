"""Définit (ou change) le mot de passe des pages Riverwood (/stats, /quetes, /rappels).

    python3 -B website-recipes/tools/mot_de_passe.py

Demande le mot de passe deux fois (rien ne s'affiche à la frappe), l'enregistre haché (PBKDF2-SHA256 + sel)
dans riverwood.local.json (ignoré par Git), et crée le secret du cookie s'il manque.
Changer le mot de passe déconnecte toutes les sessions ouvertes. Le site relit le fichier à chaque visite :
pas besoin de le redémarrer.
"""
import getpass
import os
import secrets
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import access  # noqa: E402

MIN_LENGTH = 10


def main():
    config = access.load_config()
    first = getpass.getpass("Nouveau mot de passe (10 caractères au moins) : ")
    if len(first) < MIN_LENGTH:
        sys.exit("Trop court : rien n'est changé.")
    if getpass.getpass("Encore une fois : ") != first:
        sys.exit("Les deux saisies diffèrent : rien n'est changé.")
    config["password_hash"] = access.hash_password(first)
    if len(str(config.get("cookie_secret", ""))) < 32 or not str(config.get("cookie_secret", "")).isalnum():
        config["cookie_secret"] = secrets.token_hex(32)
    config.setdefault("claim_id", "")
    access.save_config(config)
    if hasattr(os, "getuid") and os.getuid() == 0:   # lancé en root dans le conteneur : le site tourne en nobody
        try:
            os.chown(access.CONFIG_PATH, int(os.environ.get("PUID", "99")), int(os.environ.get("PGID", "100")))
        except OSError:
            pass
    print(f"Mot de passe enregistré dans {access.CONFIG_PATH}")
    if not str(config.get("claim_id", "")).isdigit():
        print("Penser à remplir claim_id (ID de la colonie Riverwood sur BitJita) dans ce fichier.")


if __name__ == "__main__":
    main()

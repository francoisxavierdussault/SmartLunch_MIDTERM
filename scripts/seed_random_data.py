#!/usr/bin/env python3
import base64
import calendar
import datetime as dt
import hashlib
import os
import random
import shutil
import sqlite3
import sys
import uuid

FIRST_NAMES_PARENT = [
    "Sophie", "Mathieu", "Julie", "Alexandre", "Catherine", "Nicolas", "Isabelle",
    "Guillaume", "Valérie", "Sébastien", "Amélie", "Maxime", "Geneviève", "David",
    "Stéphanie", "Olivier", "Karine", "Patrick", "Mélanie", "Simon", "Nadia", "Éric",
    "Audrey", "Benoît", "Caroline", "Frédéric", "Véronique", "Jonathan", "Chantal", "Youssef"
]

LAST_NAMES = [
    "Gagnon", "Roy", "Côté", "Bouchard", "Gauthier", "Morin", "Lavoie", "Fortin",
    "Gagné", "Ouellet", "Pelletier", "Bélanger", "Lévesque", "Bergeron", "Leblanc",
    "Paquette", "Girard", "Simard", "Boucher", "Caron", "Beaulieu", "Cloutier",
    "Poirier", "Nadeau", "Desjardins", "Fournier", "Lapointe", "Mercier", "Benali", "Nguyen"
]

FIRST_NAMES_CHILD = [
    "Léo", "Alice", "Noah", "Florence", "Liam", "Olivia", "Thomas", "Charlotte",
    "William", "Charlie", "Édouard", "Livia", "Nathan", "Béatrice", "Jacob", "Romy",
    "Arthur", "Clara", "Raphaël", "Zoé", "Gabriel", "Éva", "Félix", "Mia",
    "Victor", "Juliette", "Samuel", "Maëlle", "Adam", "Sofia", "Louis", "Jade"
]

FOOD_PREFERENCES = [
    "", "", "", "Sans ketchup", "Sauce à part", "Sans oignons",
    "Portion normale", "Sans fromage", "Pas de mayonnaise", "Bien cuit",
    "Sans sauce épicée", "Beaucoup de légumes"
]

CLASSES = ["M-01", "E-11", "E-12", "E-21", "E-22", "E-31", "E-32", "E-41", "E-42", "E-51", "E-52", "E-61", "E-62"]

TARGET_MEQ_CODES = [
    "762032",  # École Saint-Jean-Baptiste-de-la-Salle (Montréal)
    "763117",  # École Sainte-Catherine-Labouré (Montréal)
]


def hash_password_smartlunch(password: str, iterations: int = 210_000) -> str:
    salt = os.urandom(16)
    dk = hashlib.pbkdf2_hmac("sha512", password.encode("utf-8"), salt, iterations, dklen=32)
    return f"$PBKDF2-SHA512$v=1$i={iterations}${base64.b64encode(salt).decode()}${base64.b64encode(dk).decode()}"


def slugify_email(first: str, last: str, suffix: int) -> str:
    replacements = str.maketrans("éèêëàâäîïôöùûüçÉÈÊËÀÂÄÎÏÔÖÙÛÜÇ '-", "eeeeaaaiioouuuceeeeaaaiioouuuc...")
    f = first.translate(replacements).lower()
    l = last.translate(replacements).lower()
    return f"{f}.{l}.{suffix}@demo.smartlunch.local"


def insert_user(cur, full_name: str, email: str, password_hash: str, role_id: str, school_id: int, balance: float) -> str:
    user_id = str(uuid.uuid4())
    norm = email.upper()
    cur.execute(
        """
        INSERT INTO AspNetUsers (
            Id, FullName, CreditBalance, SchoolId,
            UserName, NormalizedUserName, Email, NormalizedEmail,
            EmailConfirmed, PasswordHash, SecurityStamp, ConcurrencyStamp,
            PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled,
            LockoutEnd, LockoutEnabled, AccessFailedCount
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, 1, ?, ?, ?, NULL, 0, 0, NULL, 1, 0)
        """,
        (
            user_id, full_name, f"{balance:.2f}", school_id,
            email, norm, email, norm,
            password_hash, uuid.uuid4().hex.upper(), str(uuid.uuid4()),
        ),
    )
    cur.execute("INSERT INTO AspNetUserRoles (UserId, RoleId) VALUES (?, ?)", (user_id, role_id))
    return user_id


def main():
    db_path = sys.argv[1] if len(sys.argv) > 1 else "/var/lib/docker/volumes/smartlunch_smartlunch_data/_data/smartlunch.db"
    if not os.path.exists(db_path):
        print(f"ERROR: Database not found at {db_path}")
        sys.exit(1)

    backup_path = f"{db_path}.bak.{dt.datetime.now().strftime('%Y%m%d_%H%M%S')}"
    shutil.copy2(db_path, backup_path)
    print(f"[OK] Backup created: {backup_path}")

    rng = random.Random()
    now_utc = dt.datetime.now(dt.timezone.utc)
    today = dt.date.today()

    parent_pw_hash = hash_password_smartlunch("Parent123!")
    admin_pw_hash = hash_password_smartlunch("Admin123!")

    conn = sqlite3.connect(db_path, timeout=30)
    conn.execute("PRAGMA foreign_keys = ON;")
    cur = conn.cursor()

    roles = {name: rid for rid, name in cur.execute("SELECT Id, Name FROM AspNetRoles").fetchall()}
    parent_role_id = roles.get("Parent")
    admin_role_id = roles.get("Administrator")
    if not parent_role_id or not admin_role_id:
        print("ERROR: Expected Identity roles (Parent, Administrator) not found.")
        sys.exit(1)

    meals = cur.execute("SELECT Id, Name, Price FROM Meals").fetchall()
    allergies = cur.execute("SELECT Id, Name FROM Allergies").fetchall()
    if len(meals) < 3:
        print("ERROR: At least 3 meals are required in Meals table.")
        sys.exit(1)

    selected_schools = []
    seen_ids = set()
    for code in TARGET_MEQ_CODES:
        row = cur.execute("SELECT Id, Name, City FROM Schools WHERE MeqCode = ? AND IsActive = 1", (code,)).fetchone()
        if row and row[0] not in seen_ids:
            selected_schools.append(row)
            seen_ids.add(row[0])

    for city in ["Laval", "Longueuil", "Brossard", "Terrebonne", "Repentigny", "Montréal"]:
        if len(selected_schools) >= 6:
            break
        candidates = cur.execute(
            "SELECT Id, Name, City FROM Schools WHERE City = ? AND IsActive = 1 ORDER BY RANDOM() LIMIT 5",
            (city,),
        ).fetchall()
        for row in candidates:
            if row[0] not in seen_ids:
                selected_schools.append(row)
                seen_ids.add(row[0])
                break

    existing_emails = {r[0].lower() for r in cur.execute("SELECT Email FROM AspNetUsers WHERE Email IS NOT NULL").fetchall()}

    created_admins = 0
    created_parents = 0
    created_children = 0
    created_menus = 0
    created_orders = 0
    created_topups = 0

    suffix_counter = rng.randint(100, 899)
    days_in_month = calendar.monthrange(today.year, today.month)[1]

    for school_id, school_name, school_city in selected_schools:
        has_admin = cur.execute(
            """
            SELECT 1 FROM AspNetUsers u
            JOIN AspNetUserRoles ur ON ur.UserId = u.Id
            WHERE u.SchoolId = ? AND ur.RoleId = ? LIMIT 1
            """,
            (school_id, admin_role_id),
        ).fetchone()

        if not has_admin:
            first = rng.choice(FIRST_NAMES_PARENT)
            last = rng.choice(LAST_NAMES)
            suffix_counter += 1
            email = slugify_email(first, last, suffix_counter).replace("@demo.", "@dir.")
            while email in existing_emails:
                suffix_counter += 1
                email = slugify_email(first, last, suffix_counter).replace("@demo.", "@dir.")
            existing_emails.add(email)
            insert_user(cur, f"Dir. {first} {last}", email, admin_pw_hash, admin_role_id, school_id, 0.0)
            created_admins += 1

        existing_menus = {
            r[0]: (r[1], r[2])
            for r in cur.execute(
                "SELECT MenuDate, Id, IsClosed FROM DailyMenus WHERE SchoolId = ? AND MenuDate LIKE ?",
                (school_id, f"{today.year:04d}-{today.month:02d}-%"),
            ).fetchall()
        }

        school_open_menus = []
        for day in range(1, days_in_month + 1):
            d = dt.date(today.year, today.month, day)
            if d.weekday() >= 5:
                continue
            d_str = d.isoformat()
            if d_str in existing_menus:
                menu_id, is_closed = existing_menus[d_str]
                if not is_closed:
                    menu_meals = cur.execute(
                        "SELECT m.Id, m.Name, m.Price FROM DailyMenuMeals dmm JOIN Meals m ON m.Id = dmm.MealId WHERE dmm.DailyMenuId = ?",
                        (menu_id,),
                    ).fetchall()
                    if menu_meals:
                        school_open_menus.append((menu_id, d_str, menu_meals))
                continue

            is_closed = 1 if (d.month == 12 and d.day == 25) else 0
            cur.execute(
                "INSERT INTO DailyMenus (SchoolId, MenuDate, IsClosed) VALUES (?, ?, ?)",
                (school_id, d_str, is_closed),
            )
            menu_id = cur.lastrowid
            created_menus += 1
            if not is_closed:
                picked = rng.sample(meals, 3)
                for m_id, _, _ in picked:
                    cur.execute("INSERT INTO DailyMenuMeals (DailyMenuId, MealId) VALUES (?, ?)", (menu_id, m_id))
                school_open_menus.append((menu_id, d_str, picked))

        for _ in range(5):
            p_first = rng.choice(FIRST_NAMES_PARENT)
            p_last = rng.choice(LAST_NAMES)
            suffix_counter += 1
            email = slugify_email(p_first, p_last, suffix_counter)
            while email in existing_emails:
                suffix_counter += 1
                email = slugify_email(p_first, p_last, suffix_counter)
            existing_emails.add(email)

            topup_amount = rng.choice([25.0, 50.0, 75.0, 100.0])
            balance = topup_amount
            parent_id = insert_user(cur, f"{p_first} {p_last}", email, parent_pw_hash, parent_role_id, school_id, balance)
            created_parents += 1

            provider = rng.choice(["Stripe", "PayPal"])
            ref_code = f"SL-CR-{today.strftime('%Y%m%d')}-{uuid.uuid4().hex[:6].upper()}"
            tx_time = (now_utc - dt.timedelta(days=rng.randint(1, 12), hours=rng.randint(0, 10))).strftime("%Y-%m-%d %H:%M:%S")
            cur.execute(
                """
                INSERT INTO CreditTopUpOrders (ParentId, ReferenceCode, Amount, PaymentProvider, Status, IsDevValidated, CreatedAt, CompletedAt)
                VALUES (?, ?, ?, ?, 'Completed', 1, ?, ?)
                """,
                (parent_id, ref_code, f"{topup_amount:.2f}", provider, tx_time, tx_time),
            )
            cur.execute(
                """
                INSERT INTO CreditTransactions (ParentId, OrderId, Amount, Type, CreatedAt, Description)
                VALUES (?, NULL, ?, 'Added', ?, ?)
                """,
                (parent_id, f"{topup_amount:.2f}", tx_time, f"Recharge de crédits via {provider} (Validation DEV · {ref_code})"),
            )
            created_topups += 1

            num_children = rng.choice([1, 1, 2])
            used_child_names = set()
            for _ in range(num_children):
                c_first = rng.choice([n for n in FIRST_NAMES_CHILD if n not in used_child_names])
                used_child_names.add(c_first)
                cur.execute(
                    """
                    INSERT INTO Children (ParentId, SchoolId, FirstName, LastName, ClassNumber, FoodPreferences)
                    VALUES (?, ?, ?, ?, ?, ?)
                    """,
                    (parent_id, school_id, c_first, p_last, rng.choice(CLASSES), rng.choice(FOOD_PREFERENCES)),
                )
                child_id = cur.lastrowid
                created_children += 1

                if allergies and rng.random() < 0.45:
                    for a_id, _ in rng.sample(allergies, k=rng.choice([1, 1, 2])):
                        cur.execute("INSERT OR IGNORE INTO ChildAllergies (ChildId, AllergyId) VALUES (?, ?)", (child_id, a_id))

                today_str = today.isoformat()
                chosen_menus = []
                for m_entry in school_open_menus:
                    if m_entry[1] == today_str and rng.random() < 0.7:
                        chosen_menus.append(m_entry)
                    elif rng.random() < 0.35:
                        chosen_menus.append(m_entry)

                for menu_id, d_str, menu_meals in chosen_menus[:8]:
                    m_id, m_name, m_price_raw = rng.choice(menu_meals)
                    m_price = float(m_price_raw)
                    extra = 1 if rng.random() < 0.25 else 0
                    total = round(m_price + (1.50 if extra else 0.0), 2)

                    is_cancelled = (d_str != today_str) and (rng.random() < 0.12)
                    status = "Cancelled" if is_cancelled else "Active"
                    created_at = (now_utc - dt.timedelta(days=rng.randint(0, 6))).strftime("%Y-%m-%d %H:%M:%S")
                    cancelled_at = now_utc.strftime("%Y-%m-%d %H:%M:%S") if is_cancelled else None

                    cur.execute(
                        """
                        INSERT INTO Orders (ChildId, MealId, DailyMenuId, OrderDate, HasExtraPortion, TotalPrice, Status, CreatedAt, CancelledAt)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
                        """,
                        (child_id, m_id, menu_id, d_str, extra, f"{total:.2f}", status, created_at, cancelled_at),
                    )
                    order_id = cur.lastrowid
                    created_orders += 1

                    if balance >= total:
                        balance = round(balance - total, 2)
                        cur.execute(
                            """
                            INSERT INTO CreditTransactions (ParentId, OrderId, Amount, Type, CreatedAt, Description)
                            VALUES (?, ?, ?, 'Used', ?, ?)
                            """,
                            (parent_id, order_id, f"{total:.2f}", created_at, f"Paiement du repas {m_name} ({total:.2f} $)"),
                        )
                        if is_cancelled:
                            balance = round(balance + total, 2)
                            cur.execute(
                                """
                                INSERT INTO CreditTransactions (ParentId, OrderId, Amount, Type, CreatedAt, Description)
                                VALUES (?, ?, ?, 'Added', ?, ?)
                                """,
                                (parent_id, order_id, f"{total:.2f}", cancelled_at, f"Remboursement pour annulation du repas {m_name} du {d_str}"),
                            )

            cur.execute("UPDATE AspNetUsers SET CreditBalance = ? WHERE Id = ?", (f"{balance:.2f}", parent_id))

    conn.commit()
    conn.close()

    print(
        f"[DONE] Added random data across {len(selected_schools)} schools:\n"
        f"  - Directors: {created_admins}\n"
        f"  - Parents:   {created_parents} (password: Parent123!)\n"
        f"  - Children:  {created_children}\n"
        f"  - Menus:     {created_menus}\n"
        f"  - Orders:    {created_orders}\n"
        f"  - Top-ups:   {created_topups}"
    )
    for sid, sname, scity in selected_schools:
        print(f"  * [{sid}] {sname} ({scity})")


if __name__ == "__main__":
    main()

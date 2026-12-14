# Rencana Desain & Arsitektur: Restaurant Rush 🍽️
**Pengembang:** Prima  
**Genre:** 3D Time Management / Diner Dash Simulator  
**Engine:** Unity 2022.3 LTS (URP)  
**Dokumen Referensi:** Game Design Document: Restaurant Rush v1.0  
**Lokasi Modul:** `Assets/Games/Prima/`  

---

## 1. Arsitektur Aset & Folder (`Assets/Games/Prima/`)
```text
Assets/Games/Prima/
├── Audio/
│   ├── sfx_door_bell.wav       (Bel pintu saat pelanggan datang)
│   ├── sfx_coin_earn.wav       (Suara koin saat pelanggan membayar)
│   ├── sfx_food_ready.wav      (Bel dapur 'ding' saat pesanan matang)
│   ├── sfx_order_take.wav      (Suara mencatat pesanan)
│   ├── sfx_dish_clean.wav      (Suara membersihkan piring)
│   ├── sfx_angry_leave.wav     (Suara pelanggan marah/kehabisan kesabaran)
│   ├── bgm_cozy_bistro.wav     (BGM cafe bistro santai & ceria)
│   └── generate_audio.py       (Generator audio sintesis WAV)
├── Data/
│   ├── SO_Level_1.asset s/d SO_Level_5.asset (ScriptableObject data tiap level)
├── Materials/
│   ├── Mat_Floor_Wood.mat      (Lantai kayu hangat area makan)
│   ├── Mat_Floor_Kitchen.mat   (Ubin keramik area dapur)
│   ├── Mat_Wall_Cozy.mat       (Dinding kafe bernuansa hangat)
│   ├── Mat_Table_Wood.mat & Mat_TableCloth.mat (Meja & taplak meja)
│   ├── Mat_Chair_Cushion.mat   (Bantalan kursi bistro merah)
│   ├── Mat_Kitchen_Steel.mat   (Counter dapur stainless steel)
│   ├── Mat_Burner_Glow.mat     (Kompor menyala dengan emisi oranye)
│   ├── Mat_Waiter_Vest.mat & Mat_Waiter_Apron.mat (Seragam & celemek pelayan)
│   ├── Mat_Customer_Shirt_*.mat (Variasi pakaian pelanggan)
│   └── Mat_Food_*.mat          (Material Burger, Pizza, Minuman, Es Krim)
├── Prefabs/
│   ├── PF_DiningTable.prefab   (Meja makan + 2 kursi + nomor meja 3D + anchor makanan)
│   ├── PF_KitchenCounter.prefab(Counter dapur + kompor + rak tiket + tempat saji)
│   ├── PF_EntranceQueue.prefab (Keset pintu masuk + 4 titik antrean pelanggan)
│   ├── PF_DishStation.prefab   (Tempat cuci piring & pembuangan piring kotor)
│   ├── PF_Waiter.prefab        (Karakter pelayan + NavMeshAgent + nampan)
│   ├── PF_Customer.prefab      (Karakter pelanggan + NavMeshAgent + head anchor)
│   └── PF_Burger, PF_Pizza, PF_Drink, PF_IceCream
├── Scenes/
│   └── Game_Prima.unity        (Scene utama gameplay Restaurant Rush)
└── Scripts/
    ├── MultiverseArcade.Prima.asmdef
    ├── Core/
    │   └── RestaurantGameEntry.cs (Implementasi kontrak IArcadeGame ke Hub)
    ├── Data/
    │   ├── RestaurantEnums.cs  (MenuItemType, TableState, CustomerState)
    │   └── SO_RestaurantLevel.cs (ScriptableObject pengaturan per level)
    ├── Environment/
    │   ├── DiningTable.cs      (Logika status meja, kursi, dan makanan)
    │   ├── KitchenCounter.cs   (Logika stasiun pesanan, kompor, dan saji)
    │   ├── QueueArea.cs        (Manajemen antrean di pintu masuk)
    │   └── DishStation.cs      (Stasiun piring kotor)
    ├── Player/
    │   └── WaiterController.cs (Pergerakan pelayan via NavMesh & nampan)
    └── Customer/
        └── CustomerController.cs (Status pelanggan, kesabaran, & pesanan)
```

---

## 2. World Layout Restoran (`Game_Prima.unity`)
Restoran dirancang dengan proporsi **18 × 17 unit** dengan sudut pandang **Kamera Isometrik Top-Down (sudut 50°)**:
1. **Kitchen Zone (Sisi Belakang / Atas):**
   - Dilengkapi lantai keramik higienis.
   - Counter dapur panjang di tengah dengan kompor gas berpijar, tempat masak, dan rak tiket pesanan.
   - Stasiun cuci piring di sudut kanan atas.
   - Partisi kayu dengan *service window* terbuka ke arah ruang makan.
2. **Dining Hall (Sisi Tengah):**
   - 6 Meja makan (Meja 1 s/d Meja 6) tersusun simetris 2 baris x 3 kolom.
   - Masing-masing meja dilengkapi 2 kursi, taplak meja, label nomor meja 3D, dan lampu gantung hangat (*warm light*).
   - Jarak antar meja lega agar `NavMeshAgent` pelayan dan pelanggan tidak bertabrakan.
3. **Entrance & Queue Area (Sisi Kiri Depan):**
   - Pintu masuk dengan keset selamat datang.
   - Jalur antrean dengan 4 spot lingkaran di lantai tempat pelanggan baru menunggu.
4. **Cashier / Waiter Station (Sisi Kanan Depan):**
   - Meja kasir dengan mesin kasir/POS terminal.
   - Titik awal pelayan berdiri saat ronde dimulai.
5. **Dekorasi & Pencahayaan:**
   - Dinding kafe dengan lis kayu dan jendela samping.
   - Tanaman hias monstera dalam pot tanah liat di sudut-sudut ruangan.
   - Pencahayaan hangat dari Directional Light dan Point Light lembut di setiap meja.

---

## 3. Integrasi Global Hub Multiverse Arcade
- **Scene:** Terdaftar di build scene index 6 (`Assets/Games/Prima/Scenes/Game_Prima.unity`).
- **Data Kartu Hub:** Terdaftar di `GameRegistry` melalui `GameInfo_Prima.asset` dengan status `isEnabled = true`.
- **Kontrak `IArcadeGame`:** `RestaurantGameEntry.cs` menjamin jeda game (`Esc`), resume, restart, dan kembali ke menu utama berjalan mulus tanpa merusak state manager global.
- **Builder Editor:** Tombol satu klik di menu Unity:
  **`Tools > Multiverse Arcade > 🍽️ Build Restaurant Rush (Prima)`**

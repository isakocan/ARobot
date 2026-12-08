#!/bin/bash
# TRELLIS.2 Colab kurulumunu adım adım anlatır. Her adımdan sonra Enter'a bas.
# Gereken değerleri sırası gelince panoya kopyalar, sen yalnız Cmd+V yaparsın.
# Kullanım: bash tools/gorsel_pilot/colab_rehber.sh

ANAHTAR=~/.config/trellis_api_key
HF_JETON=~/.cache/huggingface/token
ADRES=~/.config/trellis_url
NOT_DEFTERI="https://colab.research.google.com/github/soundling/TRELLIS.2-Colab/blob/main/trellis2_l4_ngrok_api.ipynb"
DINO="https://huggingface.co/facebook/dinov3-vitl16-pretrain-lvd1689m"

adim() { echo; echo "=============================================="; echo "$1"; echo "=============================================="; }
bekle() { echo; read -r -p ">>> Bitince Enter'a bas " _; }

[ -f "$ANAHTAR" ] || { python3 -c "import secrets; print(secrets.token_urlsafe(32))" > "$ANAHTAR"; chmod 600 "$ANAHTAR"; }

adim "ADIM 1/6: Hugging Face model izni (DINOv3)"
echo "Tarayıcıda DINOv3 sayfası açılıyor. Sayfadaki formu doldur:"
echo "  First Name     : adın"
echo "  Last Name      : soyadın"
echo "  Date of birth  : doğum tarihin"
echo "  Country        : Turkey"
echo "  Affiliation    : Yildiz Technical University"
echo "  Job title      : Student"
echo "Altta onay kutusu varsa işaretle, en alttaki Submit / Agree düğmesine bas."
echo "Sayfanın üstünde 'You have been granted access' görürsen tamam."
echo "'pending' (bekliyor) yazarsa Meta'nın onaylaması gerekiyor, yine devam et, Colab'da 401/403 hatası çıkarsa onayı bekleriz."
open "$DINO"
bekle

adim "ADIM 2/6: Colab not defterini aç, L4 seç"
echo "Tarayıcıda Colab not defteri açılıyor."
echo "Üst menü: Runtime (Çalışma zamanı) > Change runtime type (Çalışma zamanı türünü değiştir)"
echo "  Hardware accelerator: L4 GPU   (High RAM seçeneği varsa onu da aç)   > Save"
open "$NOT_DEFTERI"
bekle

adim "ADIM 3/6: Secrets'a NGROK_AUTHTOKEN ekle"
echo "Colab'da sol kenardaki ANAHTAR simgesine (Secrets) tıkla > 'Add new secret'."
echo "  Name : NGROK_AUTHTOKEN"
echo "  Value: ngrok sekmesindeki authtoken (ngrok sayfasındaki Copy düğmesiyle kopyala, buraya Cmd+V)"
echo "  Satırın solundaki 'Notebook access' düğmesini aç."
bekle

adim "ADIM 4/6: Secrets'a HF_TOKEN ekle"
if [ -f "$HF_JETON" ]; then
  pbcopy < "$HF_JETON"
  echo "Daha önce terminalde girdiğin Hugging Face anahtarı PANOYA KOPYALANDI (yenisi gerekmiyor)."
else
  echo "Yerel Hugging Face anahtarı bulunamadı. https://huggingface.co/settings/tokens adresinden 'Read' anahtar oluşturup kopyala."
fi
echo "  'Add new secret' > Name: HF_TOKEN   Value: Cmd+V   > Notebook access düğmesini aç."
bekle

adim "ADIM 5/6: Secrets'a TRELLIS_API_KEY ekle"
pbcopy < "$ANAHTAR"
echo "Mac'teki betiğin kullanacağı anahtar PANOYA KOPYALANDI."
echo "  'Add new secret' > Name: TRELLIS_API_KEY   Value: Cmd+V   > Notebook access düğmesini aç."
bekle
printf '' | pbcopy

adim "ADIM 6/6: Hücreleri çalıştır, adresi buraya yapıştır"
echo "Not defterindeki bölümleri 1'den 7'ye sırayla çalıştır (her hücrenin solundaki ▶ düğmesi)."
echo "İlk kurulum 15-30 dk sürebilir. Bu sırada GPU kullanımının 0 görünmesi normal."
echo "Erişim izni sorarsa (Secrets, Drive) izin ver."
echo "Bir hücre hata verirse hatanın son satırlarını Claude'a yapıştır."
echo "Sonunda 'Model ready' ve 'API URL: https://....ngrok....' gibi bir satır çıkacak."
echo
read -r -p ">>> O https://... adresini buraya yapıştır ve Enter'a bas: " URL
URL="${URL%/}"
echo "$URL" > "$ADRES"
echo
echo "Bağlantı deneniyor..."
if curl -s --max-time 30 -H "Authorization: Bearer $(cat "$ANAHTAR")" -H "ngrok-skip-browser-warning: 1" "$URL/health"; then
  echo; echo; echo "TAMAM. Claude'a 'adres hazır' de."
else
  echo; echo "Bağlanamadı. Adresi kontrol et ya da Claude'a söyle."
fi

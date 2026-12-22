## 字型

`assets/Nightgazer12.bin` 包含 15,939 個 12×12 單色字形。執行時只將所需字形加入複製的 NGUI 圖集。要調整個別字形，可修改 `tools/build_bitmap.py` 中的 `OVERRIDES`，例如「啟」字的左右結構。

原始碼包與玩家安裝包均不含 TTF。一般建置、編輯詞表及遊玩都直接使用上述點陣字型。

### 重新產生點陣字型（選用）

1. 從 [夜照飛點陣字型系列](https://github.com/scott0107000/Nightgazer-Bitmap) 下載一般字重的 [Nightgazer12.ttf](https://github.com/scott0107000/Nightgazer-Bitmap/blob/main/Nightgazer12.ttf)。
2. 將檔案放在專案根目錄，與 `README.md` 同一層。
3. 在專案根目錄安裝 fontTools 並執行下列指令。轉檔會更新 `assets/Nightgazer12.bin`，完成後請重新建置 DLL。

```powershell
python -m pip install fonttools==4.57.0
python tools/build_bitmap.py
python tools/build_bitmap.py --check
```
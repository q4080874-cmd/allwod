# 第三方数据与许可

all wod 自身的代码以 GNU General Public License v3.0 发布，全文见根目录 `LICENSE`。

以下生成文件里嵌入了第三方数据，各自遵循原来的许可：

## 1. mozillazg/pinyin-data —— 汉字拼音

- 文件：`allwod/src/TranslitData.cs`（汉字部分，44,440 字）
- 来源：https://github.com/mozillazg/pinyin-data
- 许可：MIT License

## 2. Unidecode —— 其他文字转写

- 文件：`allwod/src/TranslitData.cs`（汉字以外的部分）
- 来源：https://pypi.org/project/Unidecode/
- 许可：GNU General Public License v2 or later（GPL-2+）

## 3. EDRDG —— JMdict / KANJIDIC2 / enamdict

- 文件：`allwod/src/JapaneseData.cs`
- 来源：https://www.edrdg.org/
- 许可：Creative Commons Attribution-ShareAlike 4.0 International（CC BY-SA 4.0）
- 版权：Electronic Dictionary Research and Development Group（EDRDG）

This package uses the JMdict, KANJIDIC2 and enamdict dictionary files. These files are the property of the Electronic Dictionary Research and Development Group, and are used in conformance with the Group's licence. See https://www.edrdg.org/edrdg/licence.html

## 4. japanese-personal-name-dataset —— 名字

- 文件：`allwod/src/JapaneseData.cs`（名字部分）
- 来源：https://github.com/shuheilocale/japanese-personal-name-dataset
- 许可：MIT License
- 版权：shuheilocale

## 5. japanese-family-names —— 姓氏

- 文件：`allwod/src/JapaneseData.cs`（姓氏部分）
- 来源：https://github.com/siikamiika/japanese-family-names
- 说明：原仓库未标注许可证；其中的姓氏读音数据来源于 myoji-yurai.net（https://myoji-yurai.net/）。这部分数据的使用权限请自行确认。

# DropPin

Unity Editor上で、アバター向けツールへのアバター割り当てを簡略化するエディター拡張です。

[English](README.md)

## 概要

DropPinは、登録したアバター向けツールに対して、選択中のアバターを自動的に割り当てるツールです。

各ツールのアバター参照先を学習することで、GameObjectのコンテキストメニューから直接ツールを起動できるようになります。

## 動作環境

- Unity 2022.3.22f1

## インストール

C#ファイルをUnityプロジェクト内の `Assets/nur_ieren/DropPin` に配置してください。

## 使い方

1. 登録したいアバター向けツールを開きます。
2. Unityのメニューから `nur_ieren > DropPin` を開きます。
3. ツールを選択し、必要に応じて表示名を編集して「学習開始」をクリックします。
4. 対象ツールのアバター欄にアバターをドラッグ＆ドロップします。
5. 変更された欄が検出され、ツールが登録されます。候補が複数見つかった場合は、アバターを入れた欄を選択してください。

同じツールを再登録すると、以前の登録が上書きされます。

登録後はHierarchyでアバターを選択し、`GameObject > DropPin` からツールを起動すると、アバターが自動的に割り当てられます。

## 作者

- nur_ieren
- vor_ges

## ライセンス

このプロジェクトは [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0)（SPDX: `PolyForm-Noncommercial-1.0.0`）で提供します。

- 個人利用、趣味、研究、教育機関・非営利団体・公的機関などでの**非営利目的**の利用・改変・再配布が可能です
- 営利目的での利用（会社の業務での利用など）は許可されません
- 再配布する場合は、ライセンスの条件（または上記 URL）と、下記の `Required Notice` の行を付けてください
- OSI の定義する「オープンソース」ではなく、ソース公開型のライセンスです

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`

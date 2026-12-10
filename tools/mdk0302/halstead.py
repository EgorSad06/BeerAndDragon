#!/usr/bin/env python3
"""Метрики Холстеда и цикломатическая сложность метода C# (МДК.03.02 ПЗ-3, Р4).

  python tools/mdk0302/halstead.py <файл.cs> <Метод> [--tokens]

Правило подсчёта (записано ДО подсчёта, docs/mdk0302/pz03/metrics.md, и применяется ко всем фрагментам одинаково):
  1. Считается тело метода -- от его внешней '{' до парной '}', сами эти скобки не считаются; заголовок
     (модификаторы, тип результата, имя, параметры) не считается.
  2. ОПЕРАТОРЫ:
     - ключевые слова: if else for foreach in while do switch case default break continue return throw try catch
       finally new using is as when out ref var-объявление не считается (см. п. 4);
     - знаки операций: = += -= *= /= %= ++ -- + - * / % == != < > <= >= && || ! ?? ?. => . и тернарная пара '? :'
       (одно вхождение на пару);
     - разделитель ';';
     - пара круглых скобок '( )' -- одно вхождение на пару (условие, группировка, приведение типа), КРОМЕ скобок
       вызова метода; пара '[ ]' -- одно вхождение;
     - вызов метода или конструктора -- один оператор по имени: Min(), Write(), FileStream() (скобки вызова в него входят);
     - ',' и фигурные скобки блоков '{ }' не считаются.
  3. ОПЕРАНДЫ: имена переменных, параметров, полей, свойств, типов при обращении к статическим членам (Math в Math.Min,
     File в File.Exists); литералы -- числа, строки, символы, true, false, null. Интерполированная строка $"..." --
     один операнд-литерал (выражения внутри неё не разбираются).
  4. Не считаются: имена типов в объявлениях переменных и параметрах catch (int x, var r, catch (IOException e) --
     считается только имя e), атрибуты, комментарии, директивы препроцессора.
  5. Цикломатическая сложность V(G) = число точек решения + 1; точки решения: if, while, for, foreach, case
     (кроме default), catch, тернарный '?', &&, ||, ??, ?. и when (фильтр исключения).
Формулы: n = n1 + n2, N = N1 + N2, V = N*log2(n), D = (n1/2)*(N2/n2), E = D*V, B = V/3000.
"""
import math
import re
import sys
from collections import Counter

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

KEYWORD_OPS = {"if", "else", "for", "foreach", "in", "while", "do", "switch", "case", "default", "break", "continue",
               "return", "throw", "try", "catch", "finally", "new", "using", "is", "as", "when", "out", "ref"}
TYPE_WORDS = {"int", "long", "float", "double", "bool", "string", "object", "var", "uint", "byte", "char", "void", "decimal", "short"}
LITERAL_WORDS = {"true", "false", "null"}
SYMBOLS = ["?.", "??", "=>", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=",
           "=", "+", "-", "*", "/", "%", "<", ">", "!", "?", ":", ".", ";", ",", "(", ")", "[", "]", "{", "}"]
DECISIONS = {"if", "while", "for", "foreach", "case", "catch", "?", "&&", "||", "??", "?.", "when"}

TOKEN = re.compile(r"""
    (?P<ws>\s+)
  | (?P<comment>//[^\n]*|/\*.*?\*/)
  | (?P<pre>^\s*\#[^\n]*)
  | (?P<istr>\$@?"(?:[^"\\]|\\.|"")*")
  | (?P<str>@"(?:[^"]|"")*"|"(?:[^"\\]|\\.)*")
  | (?P<chr>'(?:[^'\\]|\\.)+')
  | (?P<num>(?:0[xX][0-9a-fA-F]+|\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)[uUlLfFdDmM]*)
  | (?P<id>@?[A-Za-z_][A-Za-z0-9_]*)
  | (?P<sym>""" + "|".join(re.escape(s) for s in SYMBOLS) + r""")
""", re.S | re.M | re.X)


def tokenize(src):
    out = []
    for m in TOKEN.finditer(src):
        kind = m.lastgroup
        if kind in ("ws", "comment", "pre"):
            continue
        out.append((kind, m.group()))
    return out


def method_body(src, name):
    m = re.search(r"\b" + re.escape(name) + r"\s*(<[^>]*>)?\s*\(", src)
    while m:
        # пропускаем вызовы: ищем объявление, за которым после ')' идёт '{'
        depth, i = 0, m.end() - 1
        while i < len(src):
            if src[i] == "(":
                depth += 1
            elif src[i] == ")":
                depth -= 1
                if depth == 0:
                    break
            i += 1
        j = i + 1
        while j < len(src) and src[j] in " \t\r\n":
            j += 1
        if j < len(src) and src[j] == "{":
            depth, k = 0, j
            while k < len(src):
                if src[k] == "{":
                    depth += 1
                elif src[k] == "}":
                    depth -= 1
                    if depth == 0:
                        return src[j + 1:k]
                k += 1
        m = re.search(r"\b" + re.escape(name) + r"\s*(<[^>]*>)?\s*\(", src[m.end():]) and \
            re.compile(r"\b" + re.escape(name) + r"\s*(<[^>]*>)?\s*\(").search(src, m.end())
    raise SystemExit(f"метод {name} не найден")


def classify(tokens):
    ops, opnds, decisions = [], [], 0
    paren_stack = []      # для каждой '(' -- вызов ли это
    ternary_open = 0
    i = 0
    while i < len(tokens):
        kind, text = tokens[i]
        nxt = tokens[i + 1][1] if i + 1 < len(tokens) else ""
        prev = tokens[i - 1][1] if i > 0 else ""
        if kind == "id":
            if text in KEYWORD_OPS:
                ops.append(text)
                if text in DECISIONS:
                    decisions += 1
            elif text in LITERAL_WORDS:
                opnds.append(text)
            elif text in TYPE_WORDS:
                pass                                   # тип в объявлении -- не считается (п. 4)
            elif nxt == "(":
                ops.append(text + "()")               # вызов по имени; его скобки не считаются отдельно
                paren_stack.append("call-pending")
            elif nxt == "<" and re.match(r"[A-Z]", text) and i + 2 < len(tokens) and tokens[i + 2][0] == "id":
                pass                                   # обобщённый тип в объявлении
            elif tokens[i + 1][0] == "id" and nxt not in KEYWORD_OPS and prev not in (".",):
                pass                                   # имя типа в объявлении: "FileStream fs", "IOException e"
            else:
                opnds.append(text)
        elif kind in ("num", "str", "istr", "chr"):
            opnds.append(text if len(text) < 40 else text[:37] + "...")
        else:
            if text == "(":
                if paren_stack and paren_stack[-1] == "call-pending":
                    paren_stack[-1] = "call"
                else:
                    paren_stack.append("group")
                    ops.append("( )")
            elif text == ")":
                if paren_stack:
                    paren_stack.pop()
            elif text == "[":
                ops.append("[ ]")
            elif text in ("]", ",", "{", "}"):
                pass
            elif text == "?":
                ops.append("? :")
                decisions += 1
                ternary_open += 1
            elif text == ":":
                if ternary_open:
                    ternary_open -= 1                  # вторая половина тернарной пары
                else:
                    pass                               # метка case / именованный аргумент
            else:
                ops.append(text)
                if text in DECISIONS:
                    decisions += 1
        i += 1
    return ops, opnds, decisions


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    path, name = sys.argv[1], sys.argv[2]
    src = open(path, encoding="utf-8-sig").read()
    body = method_body(src, name)
    ops, opnds, decisions = classify(tokenize(body))
    c1, c2 = Counter(ops), Counter(opnds)
    n1, n2, N1, N2 = len(c1), len(c2), sum(c1.values()), sum(c2.values())
    n, N = n1 + n2, N1 + N2
    V = N * math.log2(n) if n > 1 else 0.0
    D = (n1 / 2) * (N2 / n2) if n2 else 0.0
    E, B = D * V, V / 3000
    print(f"Файл {path}, метод {name}; правило: docs/mdk0302/pz03/metrics.md (halstead.py)")
    if "--tokens" in sys.argv:
        print("Операторы:", ", ".join(f"{k} {v}" for k, v in sorted(c1.items(), key=lambda x: (-x[1], x[0]))))
        print("Операнды: ", ", ".join(f"{k} {v}" for k, v in sorted(c2.items(), key=lambda x: (-x[1], x[0]))))
    print(f"n1={n1} N1={N1}  n2={n2} N2={N2}  n={n} N={N}")
    print(f"V = {N}*log2({n}) = {V:.1f}   D = ({n1}/2)*({N2}/{n2}) = {D:.2f}   E = {E:.0f}   B = {B:.3f}")
    print(f"V(G) = {decisions} точек решения + 1 = {decisions + 1}")
    return 0


if __name__ == "__main__":
    sys.exit(main())

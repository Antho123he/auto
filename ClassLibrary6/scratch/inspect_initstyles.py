with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

pos = text.find("void InitStyles")
print(repr(text[pos+450:pos+700]))

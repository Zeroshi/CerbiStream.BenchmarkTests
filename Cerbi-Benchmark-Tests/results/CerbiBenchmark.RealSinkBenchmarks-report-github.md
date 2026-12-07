```

BenchmarkDotNet v0.15.8, Linux Ubuntu 24.04.5 LTS (Noble Numbat)
Intel Xeon Processor 2.40GHz, 1 CPU, 4 logical and 4 physical cores
.NET SDK 9.0.321
  [Host]     : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v4
  Job-YFEFPZ : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v4

IterationCount=10  WarmupCount=3  

```
| Method                              | Categories   | Mean        | Error       | StdDev      | Min         | Max         | Median      | Ratio | RatioSD | Gen0   | Gen1   | Gen2   | Allocated | Alloc Ratio |
|------------------------------------ |------------- |------------:|------------:|------------:|------------:|------------:|------------:|------:|--------:|-------:|-------:|-------:|----------:|------------:|
| S1_MEL_Console                      | 1-Console    |    617.0 ns |    18.99 ns |     9.93 ns |    596.0 ns |    628.3 ns |    617.8 ns |  1.00 |    0.02 | 0.0324 | 0.0019 | 0.0019 |     312 B |        1.00 |
| S1_Serilog_Console                  | 1-Console    |    656.5 ns |    14.63 ns |     8.71 ns |    646.3 ns |    672.7 ns |    654.8 ns |  1.06 |    0.02 | 0.1373 |      - |      - |    1432 B |        4.59 |
| S1_Serilog_AsyncConsole             | 1-Console    |  1,028.6 ns |    41.11 ns |    27.19 ns |    991.9 ns |  1,077.3 ns |  1,021.1 ns |  1.67 |    0.05 | 0.1392 | 0.0019 |      - |    1432 B |        4.59 |
| S1_NLog_Console                     | 1-Console    |    413.1 ns |     8.85 ns |     5.85 ns |    403.5 ns |    423.4 ns |    412.3 ns |  0.67 |    0.01 | 0.0424 | 0.0010 | 0.0010 |     419 B |        1.34 |
| S1_NLog_AsyncConsole                | 1-Console    |    304.9 ns |    14.70 ns |     9.72 ns |    288.3 ns |    318.4 ns |    301.7 ns |  0.49 |    0.02 | 0.0191 | 0.0129 |      - |     416 B |        1.33 |
| S1_Log4Net_Console                  | 1-Console    |    601.3 ns |    19.83 ns |    13.12 ns |    579.2 ns |    617.9 ns |    603.0 ns |  0.97 |    0.03 | 0.0763 |      - |      - |     597 B |        1.91 |
| S1_Log4Net_AsyncConsole             | 1-Console    | 19,482.7 ns | 3,236.26 ns | 2,140.59 ns | 17,515.8 ns | 23,037.6 ns | 18,660.8 ns | 31.58 |    3.35 | 1.7090 | 0.1221 |      - |   17542 B |       56.22 |
| S1_CerbiStream_Plain                | 1-Console    |  1,412.4 ns |    63.98 ns |    38.07 ns |  1,366.4 ns |  1,490.8 ns |  1,408.3 ns |  2.29 |    0.07 | 0.1659 |      - |      - |    1704 B |        5.46 |
| S1_CerbiStream_Lean                 | 1-Console    |    175.9 ns |     4.36 ns |     2.88 ns |    172.4 ns |    180.2 ns |    175.2 ns |  0.29 |    0.01 | 0.0296 |      - |      - |     304 B |        0.97 |
| S1_CerbiStream_Production           | 1-Console    |    171.4 ns |     4.18 ns |     2.77 ns |    164.2 ns |    173.6 ns |    172.1 ns |  0.28 |    0.01 | 0.0296 |      - |      - |     304 B |        0.97 |
| S1_CerbiStream_AsyncConsole         | 1-Console    |  1,390.0 ns |    50.98 ns |    33.72 ns |  1,359.2 ns |  1,441.3 ns |  1,373.5 ns |  2.25 |    0.06 | 0.1678 |      - |      - |    1704 B |        5.46 |
|                                     |              |             |             |             |             |             |             |       |         |        |        |        |           |             |
| S2_Serilog_File                     | 2-File       |  1,184.9 ns |    23.12 ns |    15.29 ns |  1,168.4 ns |  1,209.6 ns |  1,181.5 ns |     ? |       ? | 0.0610 | 0.0019 | 0.0019 |    5088 B |           ? |
| S2_Serilog_AsyncFile                | 2-File       |    598.7 ns |    30.60 ns |    20.24 ns |    563.6 ns |    626.7 ns |    595.7 ns |     ? |       ? | 0.0305 | 0.0267 |      - |     649 B |           ? |
| S2_NLog_File                        | 2-File       |    974.9 ns |    47.41 ns |    31.36 ns |    924.0 ns |  1,028.1 ns |    975.7 ns |     ? |       ? | 0.0553 | 0.0019 | 0.0019 |     419 B |           ? |
| S2_NLog_AsyncFile                   | 2-File       |    297.5 ns |    21.49 ns |    14.22 ns |    281.1 ns |    325.4 ns |    294.1 ns |     ? |       ? | 0.0186 | 0.0153 |      - |     418 B |           ? |
| S2_Log4Net_File                     | 2-File       |  1,638.0 ns |    79.39 ns |    52.51 ns |  1,558.9 ns |  1,707.7 ns |  1,640.3 ns |     ? |       ? | 0.0381 |      - |      - |     440 B |           ? |
| S2_Log4Net_AsyncFile                | 2-File       | 19,594.9 ns |   450.16 ns |   297.75 ns | 19,183.9 ns | 20,122.2 ns | 19,515.0 ns |     ? |       ? | 1.7090 | 0.1221 |      - |   17385 B |           ? |
| S2_CerbiStream_FileFallback         | 2-File       |  3,778.9 ns |   324.67 ns |   214.75 ns |  3,556.6 ns |  4,239.1 ns |  3,729.7 ns |     ? |       ? | 0.1183 |      - |      - |    1232 B |           ? |
|                                     |              |             |             |             |             |             |             |       |         |        |        |        |           |             |
| S3_SerilogFile_NoGovernance         | 3-Governance |  1,172.9 ns |    25.02 ns |    14.89 ns |  1,146.6 ns |  1,196.0 ns |  1,173.5 ns |     ? |       ? | 0.0629 | 0.0019 | 0.0019 |         - |           ? |
| S3_CerbiGov_SerilogFile_NoViolation | 3-Governance |  7,749.5 ns |   429.13 ns |   283.84 ns |  7,376.7 ns |  8,162.9 ns |  7,765.8 ns |     ? |       ? | 0.6638 |      - |      - |    5096 B |           ? |
| S3_CerbiGov_SerilogFile_PiiRedacted | 3-Governance |  9,397.8 ns |   978.16 ns |   646.99 ns |  8,450.9 ns | 10,131.9 ns |  9,524.8 ns |     ? |       ? | 0.7324 |      - |      - |    7544 B |           ? |
| S3_MELConsole_NoGovernance          | 3-Governance |    674.2 ns |    41.70 ns |    24.82 ns |    631.9 ns |    708.7 ns |    677.4 ns |     ? |       ? | 0.0324 | 0.0019 | 0.0019 |     312 B |           ? |
| S3_CerbiGov_MELConsole_NoViolation  | 3-Governance |  7,285.4 ns |   196.96 ns |   117.21 ns |  7,091.1 ns |  7,447.8 ns |  7,312.6 ns |     ? |       ? | 0.4272 | 0.0153 | 0.0153 |    3218 B |           ? |
| S3_CerbiGov_MELConsole_PiiRedacted  | 3-Governance |  8,202.7 ns |   203.26 ns |   134.45 ns |  8,063.7 ns |  8,457.0 ns |  8,170.4 ns |     ? |       ? | 0.5798 |      - |      - |    5896 B |           ? |

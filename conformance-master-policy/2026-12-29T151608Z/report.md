# cel-policy master

- Date and time of the report (UTC): 2026-12-29 15:16:08
- Commit of cel-expr/cel-policy (main), the data of the suite: [`c9096805335aac458c113c4450cf86602e7fd81f`](https://github.com/cel-expr/cel-policy/commit/c9096805335aac458c113c4450cf86602e7fd81f)
- Commit of great-parts/great-parts-cel: [`dac9979b2dab2104739f9ca43fad1ad11907da1a`](https://github.com/great-parts/great-parts-cel/commit/dac9979b2dab2104739f9ca43fad1ad11907da1a)
- Cell: jit, linux-x64, net11.0
- Result: 85 of 96 cases pass; the skip list of the pinned commit is not applied
- Run: https://github.com/great-parts/great-parts-cel/actions/runs/52549780655 (GitHub keeps a run for 90 days; this report does not depend on it)

```text
cel-policy master c909680: 85/96 passed, 2026-12-29 (jit, linux-x64, net11.0)
```

## Cases that fail: 11

```text
tests/cel-policy/compile_errors/aggregate_false_condition/tests.yaml(20,11): error ENG801: case 'compile_errors/aggregate_false_condition/compile/false_condition' failed: no error contains 'condition is always false'; the errors are 'Condition is always false' (jit, linux-x64, net11.0)
tests/cel-policy/compile_errors/aggregate_heterogeneous_outputs/tests.yaml(20,11): error ENG801: case 'compile_errors/aggregate_heterogeneous_outputs/compile/incompatible_types' failed: no error contains 'incompatible output types: block has output type map(string, string), but previous outputs have type int'; the errors are 'incompatible output types: block has output type int, but previous outputs have type string' (jit, linux-x64, net11.0)
tests/cel-policy/compile_errors/multiline_blank_lines/tests.yaml(20,15): error ENG801: case 'compile_errors/multiline_blank_lines/compile/undeclared_reference_after_blank_lines' failed: no error contains 'undeclared reference to \'variables'; the errors are 'match creates unreachable outputs' (jit, linux-x64, net11.0)
tests/cel-policy/compile_errors/syntax/tests.yaml(20,11): error ENG801: case 'compile_errors/syntax/compile/syntax_error' failed: no error contains 'mismatched input \'resource\''; the errors are 'syntax error: expected \')\', found \'resource\''; 'syntax error: expected \'}\', found \'2\''; 'syntax error: expected the end of the text, found \']\'' (jit, linux-x64, net11.0)
tests/cel-policy/context_pb/tests.yaml(19,15): error ENG801: case 'context_pb/valid/good spec' failed: the policy does not compile: 'undeclared reference to \'single_int32\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'single_int32\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'standalone_enum\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'repeated_nested_enum\' (in container \'cel.expr.conformance.proto3\')' (jit, linux-x64, net11.0)
tests/cel-policy/context_pb/tests.yaml(25,15): error ENG801: case 'context_pb/invalid/bad spec' failed: the policy does not compile: 'undeclared reference to \'single_int32\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'single_int32\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'standalone_enum\' (in container \'cel.expr.conformance.proto3\')'; 'undeclared reference to \'repeated_nested_enum\' (in container \'cel.expr.conformance.proto3\')' (jit, linux-x64, net11.0)
tests/cel-policy/k8s/tests.yaml(19,15): error ENG801: case 'k8s/invalid/restricted_container' failed: the policy does not compile: 'unsupported policy tag: kind'; 'unsupported policy tag: metadata'; 'unsupported policy tag: spec' (jit, linux-x64, net11.0)
tests/cel-policy/multiline_blank_lines/tests.yaml(20,15): error ENG801: case 'multiline_blank_lines/block_scalars/literal_leading_internal_trailing_blanks' failed: the policy does not compile: 'syntax error: expected an operand, found the end of the text' (jit, linux-x64, net11.0)
tests/cel-policy/multiline_blank_lines/tests.yaml(30,15): error ENG801: case 'multiline_blank_lines/block_scalars/condition_after_blank_line_enforced' failed: the policy does not compile: 'syntax error: expected an operand, found the end of the text' (jit, linux-x64, net11.0)
tests/cel-policy/multiline_blank_lines/tests.yaml(40,15): error ENG801: case 'multiline_blank_lines/block_scalars/folded_condition_and_nested_output_with_blanks' failed: the policy does not compile: 'syntax error: expected an operand, found the end of the text' (jit, linux-x64, net11.0)
tests/cel-policy/multiline_blank_lines/tests.yaml(50,15): error ENG801: case 'multiline_blank_lines/block_scalars/nested_condition_after_whitespace_line_enforced' failed: the policy does not compile: 'syntax error: expected an operand, found the end of the text' (jit, linux-x64, net11.0)
```
